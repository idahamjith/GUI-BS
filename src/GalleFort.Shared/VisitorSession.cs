namespace GalleFort.Shared;

/// <summary>
/// A signed-in visitor session for the Android app. The raw bearer token is only ever held by the
/// client; the database stores its SHA-256 digest, so a copied database cannot be used to sign in.
/// </summary>
public sealed class VisitorSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public byte[] TokenHash { get; set; } = [];
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
}
