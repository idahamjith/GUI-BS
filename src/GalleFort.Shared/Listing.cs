using System.Collections.Frozen;

namespace GalleFort.Shared;

/// <summary>Allowed values shared by the API filters and the staff editor.</summary>
public static class ListingRules
{
    public static readonly FrozenSet<string> DietTags =
        new[] { "vegetarian", "vegan", "halal" }.ToFrozenSet(StringComparer.Ordinal);
}

public enum ListingCategory { Hotel, Attraction, Food }
public enum ListingStatus { Draft, Pending, Published, Hidden }

public sealed class Listing
{
    public int Id { get; set; }
    public ListingCategory Category { get; set; }
    public ListingStatus Status { get; set; }
    public string Title { get; set; } = "";
    public string SearchTitle { get; set; } = "";
    public string Description { get; set; } = "";
    public string Address { get; set; } = "";
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public int MinPrice { get; set; }
    public int MaxPrice { get; set; }
    public int? HotelStars { get; set; }
    public string? Facilities { get; set; }
    public int? EntryFee { get; set; }
    public int? OpensAtMinute { get; set; }
    public int? ClosesAtMinute { get; set; }
    public string? Cuisine { get; set; }
    public string? MenuHighlights { get; set; }
    public string? DietTags { get; set; }
    public bool IsFeatured { get; set; }
    public Guid Version { get; set; } = Guid.NewGuid();
    public DateTime? DeletedAtUtc { get; set; }
    public List<Photo> Photos { get; } = [];
    public List<Review> Reviews { get; } = [];
}
