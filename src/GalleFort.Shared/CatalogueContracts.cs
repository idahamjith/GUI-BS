namespace GalleFort.Shared;

public sealed record BrowseFilter(string? Category, string? Q, int? MinPrice, int? MaxPrice,
    double? MinRating, bool? Featured, string? Diet, bool? OpenNow, int Page = 1, int PageSize = 20);

public sealed record PageResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

public sealed record PhotoView(string Url, string AltText, string Credit, string LicenseUrl, string SourceUrl);

public sealed record ListingSummary(int Id, string Category, string Title, string Address, int MinPrice,
    int MaxPrice, double? Rating, bool IsFeatured, PhotoView? LeadPhoto);

/// <summary>A published review. Author is the reviewer's public alias, never their email.</summary>
public sealed record ReviewView(string Author, int Rating, string Comment, DateTime CreatedAtUtc);

public sealed record ListingDetail(ListingSummary Listing, string Description, double Latitude, double Longitude,
    string? Phone, string? Email, int? HotelStars, string? Facilities, int? EntryFee,
    int? OpensAtMinute, int? ClosesAtMinute, string? Cuisine, string? MenuHighlights, string? DietTags,
    IReadOnlyList<PhotoView> Photos, IReadOnlyList<ReviewView> Reviews);

public sealed record EnquiryRequest(string? Name, string? Email, string? Message);
