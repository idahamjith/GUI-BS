using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public sealed record ReviewRow(int Id, int ListingId, string ListingTitle, string Author, int Rating, string Comment,
    ReviewStatus Status, DateTime CreatedAtUtc);

/// <summary>Staff review moderation. Editors can read the queue; only administrators publish or hide.</summary>
public interface IReviewModerationService
{
    Task<IReadOnlyList<ReviewRow>> ListAsync(StaffSession session, ReviewStatus? status);
    Task SetStatusAsync(StaffSession session, int reviewId, ReviewStatus status);
}

public sealed class ReviewModeration(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IReviewModerationService
{
    public async Task<IReadOnlyList<ReviewRow>> ListAsync(StaffSession session, ReviewStatus? status)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session);
        var reviews = db.Reviews.AsNoTracking();
        if (status is { } wanted)
            reviews = reviews.Where(review => review.Status == wanted);

        return await reviews
            .Join(db.Listings.Where(listing => listing.DeletedAtUtc == null),
                review => review.ListingId, listing => listing.Id, (review, listing) => new { review, listing.Title })
            .OrderBy(row => row.review.Status).ThenByDescending(row => row.review.CreatedAtUtc).ThenByDescending(row => row.review.Id)
            .Select(row => new ReviewRow(row.review.Id, row.review.ListingId, row.Title,
                row.review.User!.DisplayName == "" ? "Visitor #" + row.review.UserId : row.review.User.DisplayName,
                row.review.Rating, row.review.Comment, row.review.Status, row.review.CreatedAtUtc))
            .Take(500)
            .ToListAsync();
    }

    public async Task SetStatusAsync(StaffSession session, int reviewId, ReviewStatus status)
    {
        if (status is not (ReviewStatus.Published or ReviewStatus.Hidden))
            throw new InvalidOperationException("Choose publish or hide.");

        await using var db = await contexts.CreateDbContextAsync();
        var user = await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        var review = await db.Reviews.SingleOrDefaultAsync(row => row.Id == reviewId)
            ?? throw new InvalidOperationException("This review no longer exists. Refresh the list.");
        if (review.Status == status)
            return;

        review.Status = status;
        StaffGuard.Audit(db, clock, user, "Review", review.Id, review.ListingId,
            status == ReviewStatus.Published ? "PublishReview" : "HideReview");
        await db.SaveChangesAsync();
    }
}
