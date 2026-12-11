using System.Globalization;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

public sealed class ListingForm(Listing listing)
{
    public string Title { get; set; } = listing.Title;
    public string Description { get; set; } = listing.Description;
    public string Address { get; set; } = listing.Address;
    public string Latitude { get; set; } = Format(listing.Latitude);
    public string Longitude { get; set; } = Format(listing.Longitude);
    public string Phone { get; set; } = listing.Phone ?? "";
    public string Email { get; set; } = listing.Email ?? "";
    public string MinPrice { get; set; } = Format<int>(listing.MinPrice);
    public string MaxPrice { get; set; } = Format<int>(listing.MaxPrice);
    public string HotelStars { get; set; } = Format(listing.HotelStars);
    public string Facilities { get; set; } = listing.Facilities ?? "";
    public string EntryFee { get; set; } = Format(listing.EntryFee);
    public string OpensAt { get; set; } = FormatTime(listing.OpensAtMinute);
    public string ClosesAt { get; set; } = FormatTime(listing.ClosesAtMinute);
    public string Cuisine { get; set; } = listing.Cuisine ?? "";
    public string MenuHighlights { get; set; } = listing.MenuHighlights ?? "";
    public string DietTags { get; set; } = listing.DietTags ?? "";

    public Listing Read() => new()
    {
        Id = listing.Id, Version = listing.Version, Category = listing.Category,
        Title = Title, Description = Description, Address = Address, Phone = Phone, Email = Email,
        Latitude = Coordinate(Latitude, "latitude"), Longitude = Coordinate(Longitude, "longitude"),
        MinPrice = WholeNumber(MinPrice, "minimum price") ?? 0, MaxPrice = WholeNumber(MaxPrice, "maximum price") ?? 0,
        HotelStars = WholeNumber(HotelStars, "hotel stars"), Facilities = Facilities,
        EntryFee = WholeNumber(EntryFee, "entry fee"), OpensAtMinute = ParseTime(OpensAt), ClosesAtMinute = ParseTime(ClosesAt),
        Cuisine = Cuisine, MenuHighlights = MenuHighlights, DietTags = DietTags
    };

    private static string Format<T>(T? value) where T : struct, IFormattable =>
        value?.ToString(null, CultureInfo.InvariantCulture) ?? "";

    private static string FormatTime(int? minute) => minute is { } value ? $"{value / 60:00}:{value % 60:00}" : "";

    private static int? WholeNumber(string text, string name)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)) return value;
        throw new InvalidOperationException($"Enter a whole number for {name}.");
    }

    private static double? Coordinate(string text, string name)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) return value;
        throw new InvalidOperationException($"Enter a number for {name}, using a decimal point.");
    }

    private static int? ParseTime(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (TimeOnly.TryParseExact(text.Trim(), ["HH:mm", "H:mm"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var value)) return value.Hour * 60 + value.Minute;
        throw new InvalidOperationException("Enter opening and closing times as HH:mm.");
    }
}
