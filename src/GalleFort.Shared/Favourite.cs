namespace GalleFort.Shared;

/// <summary>A visitor's saved listing. The composite key (UserId, ListingId) allows one favourite per pair.</summary>
public sealed class Favourite
{
    public int UserId { get; set; }
    public int ListingId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
