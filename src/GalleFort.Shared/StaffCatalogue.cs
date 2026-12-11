using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public sealed record CatalogueCounts(int Hotels, int Attractions, int Food, int Drafts, int PendingListings,
    int Published, int Hidden, int PendingReviews, int Enquiries);

public sealed record StaffListingFilter(ListingCategory Category, string Search = "", int? MinPrice = null,
    int? MaxPrice = null, double? MinRating = null);

/// <summary>A listing as shown in the WPF manager grid, with its public rating and gallery size.</summary>
public sealed record StaffListingRow(Listing Listing, double? Rating, int ReviewCount, int PhotoCount);

public enum ListingAction { Submit, Publish, Hide, ToggleFeatured, ReturnToDraft, Delete }

/// <summary>The staff listing workflow: sign-in, dashboard counts, browsing, saving and status changes.</summary>
public interface IStaffListingService
{
    Task<StaffSession?> SignInAsync(string email, string password);
    Task<CatalogueCounts> CountsAsync(StaffSession session);
    Task<IReadOnlyList<StaffListingRow>> BrowseAsync(StaffSession session, StaffListingFilter filter);
    Task<IReadOnlyList<Enquiry>> EnquiriesAsync(StaffSession session, int take = 100);
    Task<Listing> SaveAsync(StaffSession session, Listing input);
    Task ApplyAsync(StaffSession session, int id, Guid version, ListingAction action);
}

/// <summary>
/// Listing lifecycle: Draft → Pending (editor submits) → Published (administrator approves) → Hidden.
/// Administrators can also return a Pending or Hidden listing to Draft, and delete (soft delete) any listing.
/// Every change runs these checks again here, not only in the WPF buttons.
/// </summary>
public sealed class StaffCatalogue(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IStaffListingService
{
    public async Task<StaffSession?> SignInAsync(string email, string password)
    {
        if (password.Length is < 1 or > Passwords.MaxLength || email.Trim().Length is < 1 or > Emails.MaxLength)
            return null;

        await using var db = await contexts.CreateDbContextAsync();
        var normalized = Emails.Normalize(email);
        var user = await db.Users.SingleOrDefaultAsync(row => row.NormalizedEmail == normalized);
        var candidate = user is not null && StaffGuard.IsStaff(user) ? user : null;
        if (!Passwords.Verify(candidate, password, out var rehash))
            return null;

        if (rehash)
        {
            candidate!.PasswordHash = Passwords.Hash(candidate, password);
            await db.SaveChangesAsync();
        }
        return new StaffSession(candidate!.Id, candidate.NormalizedEmail, candidate.Role);
    }

    public async Task<CatalogueCounts> CountsAsync(StaffSession session)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session);
        var active = db.Listings.Where(row => row.DeletedAtUtc == null);
        var byCategory = await active.GroupBy(row => row.Category).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);
        var byStatus = await active.GroupBy(row => row.Status).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);
        var pendingReviews = await db.Reviews.CountAsync(review => review.Status == ReviewStatus.Pending &&
            db.Listings.Any(listing => listing.Id == review.ListingId && listing.DeletedAtUtc == null));

        return new CatalogueCounts(
            byCategory.GetValueOrDefault(ListingCategory.Hotel), byCategory.GetValueOrDefault(ListingCategory.Attraction),
            byCategory.GetValueOrDefault(ListingCategory.Food),
            byStatus.GetValueOrDefault(ListingStatus.Draft), byStatus.GetValueOrDefault(ListingStatus.Pending),
            byStatus.GetValueOrDefault(ListingStatus.Published), byStatus.GetValueOrDefault(ListingStatus.Hidden),
            pendingReviews, await db.Enquiries.CountAsync());
    }

    public async Task<IReadOnlyList<StaffListingRow>> BrowseAsync(StaffSession session, StaffListingFilter filter)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session);
        var name = filter.Search.Trim().ToUpperInvariant();
        var query = db.Listings.AsNoTracking()
            .Where(row => row.Category == filter.Category && row.DeletedAtUtc == null && row.SearchTitle.Contains(name));

        // Same overlapping-range rule as the public API: a listing matches if any of its prices is in range.
        if (filter.MinPrice is int minPrice)
            query = query.Where(row => row.MaxPrice >= minPrice);
        if (filter.MaxPrice is int maxPrice)
            query = query.Where(row => row.MinPrice <= maxPrice);
        if (filter.MinRating is double minRating)
            query = query.Where(row => row.Reviews.Where(review => review.Status == ReviewStatus.Published)
                .Average(review => (double?)review.Rating) >= minRating);

        return await query.OrderBy(row => row.SearchTitle).ThenBy(row => row.Id)
            .Select(row => new StaffListingRow(row,
                row.Reviews.Where(review => review.Status == ReviewStatus.Published).Average(review => (double?)review.Rating),
                row.Reviews.Count(review => review.Status == ReviewStatus.Published),
                row.Photos.Count))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Enquiry>> EnquiriesAsync(StaffSession session, int take = 100)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session);
        return await db.Enquiries.AsNoTracking().OrderByDescending(row => row.CreatedAtUtc).ThenByDescending(row => row.Id)
            .Take(Math.Clamp(take, 1, 500)).ToListAsync();
    }

    public async Task<Listing> SaveAsync(StaffSession session, Listing input)
    {
        Validate(input, publish: false);
        await using var db = await contexts.CreateDbContextAsync();
        var user = await StaffGuard.RequireStaffAsync(db, session);
        var row = input.Id == 0
            ? new Listing { Category = input.Category }
            : await StaffGuard.LoadListingAsync(db, input.Id, input.Version);
        StaffGuard.RequireCanEdit(user, row);
        if (input.Category != row.Category)
            throw new InvalidOperationException("Choose the listing's original category.");

        row.Title = input.Title.Trim();
        row.SearchTitle = row.Title.ToUpperInvariant();
        row.Description = input.Description.Trim();
        row.Address = input.Address.Trim();
        row.Latitude = input.Latitude;
        row.Longitude = input.Longitude;
        row.Phone = Optional(input.Phone);
        row.Email = Optional(input.Email);
        row.MinPrice = row.Category == ListingCategory.Attraction ? input.EntryFee ?? 0 : input.MinPrice;
        row.MaxPrice = row.Category == ListingCategory.Attraction ? row.MinPrice : input.MaxPrice;
        row.HotelStars = row.Category == ListingCategory.Hotel ? input.HotelStars : null;
        row.Facilities = row.Category == ListingCategory.Hotel ? Optional(input.Facilities) : null;
        row.EntryFee = row.Category == ListingCategory.Attraction ? input.EntryFee : null;
        row.OpensAtMinute = row.Category == ListingCategory.Hotel ? null : input.OpensAtMinute;
        row.ClosesAtMinute = row.Category == ListingCategory.Hotel ? null : input.ClosesAtMinute;
        row.Cuisine = row.Category == ListingCategory.Food ? Optional(input.Cuisine) : null;
        row.MenuHighlights = row.Category == ListingCategory.Food ? Optional(input.MenuHighlights) : null;
        row.DietTags = row.Category == ListingCategory.Food ? NormalizeDiet(input.DietTags) : null;
        if (row.Status == ListingStatus.Published)
            Validate(row, publish: true);

        row.Version = Guid.NewGuid();
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (row.Id == 0)
        {
            db.Listings.Add(row);
            await db.SaveChangesAsync(); // assigns row.Id for the audit entry
            StaffGuard.Audit(db, clock, user, "Listing", row.Id, row.Id, "Create");
        }
        else
        {
            StaffGuard.Audit(db, clock, user, "Listing", row.Id, row.Id, "Edit");
        }
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return row;
    }

    public async Task ApplyAsync(StaffSession session, int id, Guid version, ListingAction action)
    {
        await using var db = await contexts.CreateDbContextAsync();
        var user = await StaffGuard.RequireStaffAsync(db, session, administrator: action != ListingAction.Submit);
        var row = await StaffGuard.LoadListingAsync(db, id, version);

        switch (action)
        {
            case ListingAction.Submit when row.Status == ListingStatus.Draft:
                Validate(row, publish: true);
                row.Status = ListingStatus.Pending;
                break;
            case ListingAction.Publish when row.Status != ListingStatus.Published:
                Validate(row, publish: true);
                row.Status = ListingStatus.Published;
                break;
            case ListingAction.Hide when row.Status == ListingStatus.Published:
                row.Status = ListingStatus.Hidden;
                row.IsFeatured = false;
                break;
            case ListingAction.ToggleFeatured when row.Status == ListingStatus.Published:
                row.IsFeatured = !row.IsFeatured;
                break;
            case ListingAction.ReturnToDraft when row.Status is ListingStatus.Pending or ListingStatus.Hidden:
                row.Status = ListingStatus.Draft;
                row.IsFeatured = false;
                break;
            case ListingAction.Delete:
                // Soft delete: the ID stays reserved so an old QR code never opens a different place.
                row.Status = ListingStatus.Hidden;
                row.IsFeatured = false;
                row.DeletedAtUtc = clock.GetUtcNow().UtcDateTime;
                break;
            default:
                throw new InvalidOperationException("This action is unavailable for the current listing status.");
        }

        row.Version = Guid.NewGuid();
        StaffGuard.Audit(db, clock, user, "Listing", row.Id, row.Id, action.ToString());
        await db.SaveChangesAsync();
    }

    private static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static string? NormalizeDiet(string? text)
    {
        if (Optional(text) is not { } value)
            return null;

        var tags = value.ToLowerInvariant().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct().ToArray();
        if (tags.Any(tag => !ListingRules.DietTags.Contains(tag)))
            throw new InvalidOperationException("Enter dietary tags as vegetarian, vegan or halal, separated by commas.");
        return tags.Length == 0 ? null : string.Join(',', tags);
    }

    /// <summary>
    /// Draft saves check field formats and limits. Submission and publication also require every field
    /// that the public pages depend on (description, address, coordinates and category details).
    /// </summary>
    private static void Validate(Listing row, bool publish)
    {
        if (!Enum.IsDefined(row.Category) || row.Title.Trim().Length is < 1 or > 120)
            throw new InvalidOperationException("Enter a title between 1 and 120 characters.");
        if (row.Address.Length > 220 || row.Description.Length > 4000 || row.Facilities?.Length > 1000 ||
            row.Cuisine?.Length > 100 || row.MenuHighlights?.Length > 1000)
            throw new InvalidOperationException("Shorten the address, description or category details.");
        if (row.MinPrice < 0 || row.MaxPrice < row.MinPrice || row.EntryFee < 0)
            throw new InvalidOperationException("Enter a non-negative price range and entry fee in LKR.");
        if (row.Latitude.HasValue != row.Longitude.HasValue || row.Latitude is double lat && (!double.IsFinite(lat) || Math.Abs(lat) > 90)
            || row.Longitude is double lon && (!double.IsFinite(lon) || Math.Abs(lon) > 180))
            throw new InvalidOperationException("Enter a valid pair of latitude and longitude coordinates.");
        if (row.HotelStars is < 1 or > 5)
            throw new InvalidOperationException("Hotel stars must be between 1 and 5.");
        if (row.OpensAtMinute.HasValue != row.ClosesAtMinute.HasValue ||
            row.OpensAtMinute is < 0 or >= 1440 || row.ClosesAtMinute is < 0 or >= 1440)
            throw new InvalidOperationException("Enter both opening and closing times in HH:mm format.");
        if (Optional(row.Email) is { } email && !Emails.IsValid(email))
            throw new InvalidOperationException("Enter a valid contact email.");
        if (row.Phone?.Length > 30 || row.Phone?.Any(c => !char.IsAsciiDigit(c) && c is not ('+' or '-' or ' ' or '(' or ')')) == true)
            throw new InvalidOperationException("Enter a valid contact phone number.");

        if (!publish)
            return;
        if (string.IsNullOrWhiteSpace(row.Description) || string.IsNullOrWhiteSpace(row.Address) || row.Latitude is null)
            throw new InvalidOperationException("Add a description, address and coordinates before publication.");
        if (row.Category != ListingCategory.Hotel && row.OpensAtMinute is null)
            throw new InvalidOperationException("Add opening and closing times before publication.");
        if (row.Category == ListingCategory.Attraction && row.EntryFee is null)
            throw new InvalidOperationException("Enter an entry fee or 0 for free entry.");
        if (row.Category == ListingCategory.Food && string.IsNullOrWhiteSpace(row.Cuisine))
            throw new InvalidOperationException("Enter the cuisine before publication.");
    }
}
