namespace GalleFort.Shared;

public sealed class Photo
{
    public int Id { get; set; }
    public int ListingId { get; set; }
    public string StorageName { get; set; } = "";
    public string AltText { get; set; } = "";
    public string Credit { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public int DisplayOrder { get; set; }
}
