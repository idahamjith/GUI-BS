using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public interface IListingQueryService
{
    Task<PageResult<ListingSummary>> BrowseAsync(BrowseFilter filter, CancellationToken cancellationToken);
    Task<ListingDetail?> DetailAsync(int id, CancellationToken cancellationToken);
    Task<string?> PhotoNameAsync(int id, CancellationToken cancellationToken);
}

public sealed class ListingQueries(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IListingQueryService
{
    public static readonly IReadOnlyDictionary<string, ListingCategory> Categories =
        new Dictionary<string, ListingCategory>(StringComparer.Ordinal)
        {
            ["hotel"] = ListingCategory.Hotel,
            ["attraction"] = ListingCategory.Attraction,
            ["food"] = ListingCategory.Food
        };

    /// <summary>The one visibility rule for public data: published and not deleted.</summary>
    internal static IQueryable<Listing> PublicListings(AppDbContext db) => db.Listings.AsNoTracking()
        .Where(listing => listing.Status == ListingStatus.Published && listing.DeletedAtUtc == null);

    internal static readonly Expression<Func<Listing, ListingSummary>> Summary = listing => new ListingSummary(
        listing.Id, listing.Category == ListingCategory.Hotel ? "hotel" :
            listing.Category == ListingCategory.Attraction ? "attraction" : "food",
        listing.Title, listing.Address, listing.MinPrice, listing.MaxPrice,
        listing.Reviews.Where(review => review.Status == ReviewStatus.Published).Average(review => (double?)review.Rating),
        listing.IsFeatured,
        listing.Photos.OrderBy(photo => photo.DisplayOrder).ThenBy(photo => photo.Id)
            .Select(photo => new PhotoView("/api/photos/" + photo.Id, photo.AltText, photo.Credit, photo.LicenseUrl, photo.SourceUrl))
            .FirstOrDefault());

    public async Task<PageResult<ListingSummary>> BrowseAsync(BrowseFilter filter, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var query = PublicListings(db);

        if (filter.Category is { } category)
            query = query.Where(listing => listing.Category == Categories[category]);
        if (filter.Q?.Trim().ToUpperInvariant() is { Length: > 0 } search)
            query = query.Where(listing => listing.SearchTitle.Contains(search));
        if (filter.MinPrice is int minPrice)
            query = query.Where(listing => listing.MaxPrice >= minPrice);
        if (filter.MaxPrice is int maxPrice)
            query = query.Where(listing => listing.MinPrice <= maxPrice);
        if (filter.MinRating is double minRating)
            query = query.Where(listing => listing.Reviews.Where(review => review.Status == ReviewStatus.Published)
                .Average(review => (double?)review.Rating) >= minRating);
        if (filter.Featured is bool featured)
            query = query.Where(listing => listing.IsFeatured == featured);
        if (filter.Diet is { } diet)
        {
            var tag = "," + diet + ",";
            query = query.Where(listing => listing.Category == ListingCategory.Food &&
                listing.DietTags != null && ("," + listing.DietTags + ",").Contains(tag));
        }
        if (filter.OpenNow == true)
        {
            var minute = (int)clock.GetUtcNow().ToOffset(TimeSpan.FromMinutes(330)).TimeOfDay.TotalMinutes;
            query = query.Where(listing => listing.OpensAtMinute != null && listing.ClosesAtMinute != null &&
                (listing.OpensAtMinute < listing.ClosesAtMinute
                    ? listing.OpensAtMinute <= minute && minute < listing.ClosesAtMinute
                    : listing.OpensAtMinute <= minute || minute < listing.ClosesAtMinute));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(listing => listing.SearchTitle).ThenBy(listing => listing.Id)
            .Skip((filter.Page - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(Summary).ToListAsync(cancellationToken);
        return new PageResult<ListingSummary>(items, total, filter.Page, filter.PageSize);
    }

    public async Task<ListingDetail?> DetailAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var publicItem = PublicListings(db).Where(listing => listing.Id == id);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var summary = await publicItem.Select(Summary).SingleOrDefaultAsync(cancellationToken);
        if (summary is null)
            return null;

        return await publicItem.Select(listing => new ListingDetail(summary, listing.Description,
            listing.Latitude!.Value, listing.Longitude!.Value, listing.Phone, listing.Email, listing.HotelStars,
            listing.Facilities, listing.EntryFee, listing.OpensAtMinute, listing.ClosesAtMinute,
            listing.Cuisine, listing.MenuHighlights, listing.DietTags,
            listing.Photos.OrderBy(photo => photo.DisplayOrder).ThenBy(photo => photo.Id)
                .Select(photo => new PhotoView("/api/photos/" + photo.Id, photo.AltText, photo.Credit, photo.LicenseUrl, photo.SourceUrl)).ToList(),
            listing.Reviews.Where(review => review.Status == ReviewStatus.Published)
                .OrderByDescending(review => review.CreatedAtUtc).ThenByDescending(review => review.Id)
                .Select(review => new ReviewView(review.User!.DisplayName == "" ? "Visitor" : review.User.DisplayName,
                    review.Rating, review.Comment, review.CreatedAtUtc)).ToList()))
            .SingleAsync(cancellationToken);
    }

    public async Task<string?> PhotoNameAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        return await PublicListings(db).SelectMany(listing => listing.Photos).Where(photo => photo.Id == id)
            .Select(photo => photo.StorageName).SingleOrDefaultAsync(cancellationToken);
    }
}
