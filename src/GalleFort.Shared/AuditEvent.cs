namespace GalleFort.Shared;

/// <summary>
/// One privileged staff change (listing workflow, photo, review moderation or account change).
/// Stores who did what to which record and when, but never the changed content itself.
/// </summary>
public sealed class AuditEvent
{
    public int Id { get; set; }
    public int ActorId { get; set; }

    /// <summary>The affected listing, when there is one (listing, photo and review actions).</summary>
    public int? ListingId { get; set; }

    /// <summary>Listing, Photo, Review or User.</summary>
    public string TargetType { get; set; } = "";
    public int TargetId { get; set; }
    public string Action { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
}
