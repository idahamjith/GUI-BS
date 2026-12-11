using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public enum ReviewOutcome { Created, ListingUnavailable, AlreadyReviewed }

/// <summary>Favourites and review submission for a signed-in visitor. The user ID always comes from the session.</summary>
public interface IVisitorActionService
{
    Task<IReadOnlyList<ListingSummary>> FavouritesAsync(int userId, CancellationToken cancellationToken);

    /// <summary>Saves a favourite (idempotent). Returns false if the listing is not public.</summary>
    Task<bool> SaveFavouriteAsync(int userId, int listingId, CancellationToken cancellationToken);

    /// <summary>Removes a favourite, including one whose listing was hidden since. Does nothing if absent.</summary>
    Task RemoveFavouriteAsync(int userId, int listingId, CancellationToken cancellationToken);

    Task<ReviewOutcome> SubmitReviewAsync(int userId, int listingId, ReviewInput input, CancellationToken cancellationToken);
}

public sealed class VisitorActions(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IVisitorActionService
{
    public async Task<IReadOnlyList<ListingSummary>> FavouritesAsync(int userId, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        // Hidden or deleted listings drop out of the list automatically through the public predicate.
        return await ListingQueries.PublicListings(db)
            .Where(listing => db.Favourites.Any(favourite => favourite.UserId == userId && favourite.ListingId == listing.Id))
            .OrderBy(listing => listing.SearchTitle).ThenBy(listing => listing.Id)
            .Select(ListingQueries.Summary)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> SaveFavouriteAsync(int userId, int listingId, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        if (!await ListingQueries.PublicListings(db).AnyAsync(listing => listing.Id == listingId, cancellationToken))
            return false;
        if (await db.Favourites.AnyAsync(row => row.UserId == userId && row.ListingId == listingId, cancellationToken))
            return true;

        db.Favourites.Add(new Favourite { UserId = userId, ListingId = listingId, CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A retried request saved the same pair first; the composite key keeps one row.
        }
        return true;
    }

    public async Task RemoveFavouriteAsync(int userId, int listingId, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await db.Favourites.Where(row => row.UserId == userId && row.ListingId == listingId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<ReviewOutcome> SubmitReviewAsync(int userId, int listingId, ReviewInput input, CancellationToken cancellationToken)
    {
        if (VisitorRules.ReviewErrors(input).Count > 0)
            throw new ArgumentException("Invalid review.", nameof(input));

        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (!await ListingQueries.PublicListings(db).AnyAsync(listing => listing.Id == listingId, cancellationToken))
            return ReviewOutcome.ListingUnavailable;
        if (await db.Reviews.AnyAsync(review => review.UserId == userId && review.ListingId == listingId, cancellationToken))
            return ReviewOutcome.AlreadyReviewed;

        // Every review waits for an administrator to publish it in the WPF moderation view.
        db.Reviews.Add(new Review
        {
            UserId = userId, ListingId = listingId, Rating = input.Rating!.Value, Comment = input.Comment!.Trim(),
            Status = ReviewStatus.Pending, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ReviewOutcome.AlreadyReviewed; // unique (UserId, ListingId) index
        }
        return ReviewOutcome.Created;
    }
}
