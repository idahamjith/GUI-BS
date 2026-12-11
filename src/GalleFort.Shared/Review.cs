namespace GalleFort.Shared;

public enum ReviewStatus { Pending, Published, Hidden }

/// <summary>
/// A visitor's rating and comment. New reviews start Pending; only Published reviews appear in public
/// detail pages and count towards the public average rating. One review per visitor and listing.
/// </summary>
public sealed class Review
{
    public const int MaxCommentLength = 1000;

    public int Id { get; set; }
    public int ListingId { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; } = "";
    public ReviewStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
