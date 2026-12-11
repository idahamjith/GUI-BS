using GalleFort.Admin.Infrastructure;

namespace GalleFort.Tests;

/// <summary>The website address the admin app uses for "View on website" and the QR sign.</summary>
public sealed class WebsiteAddressTests
{
    [Theory]
    [InlineData(null, "http://localhost:5000/")]
    [InlineData("  ", "http://localhost:5000/")]
    [InlineData("http://192.168.1.20:5000", "http://192.168.1.20:5000/")]
    [InlineData(" https://gallefort.example.test/places/3?x=1 ", "https://gallefort.example.test/")] // only the site root is kept
    public void Accepts_a_website_address_and_keeps_only_its_root(string? value, string expected)
    {
        Assert.Equal(expected, WebsiteAddress.Parse(value).AbsoluteUri);
    }

    [Theory]
    [InlineData("192.168.1.20:5000")] // no scheme
    [InlineData("localhost")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("ftp://example.test")]
    [InlineData("http://user:secret@example.test")]
    public void Rejects_anything_that_is_not_a_plain_website_address(string value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => WebsiteAddress.Parse(value));
        Assert.Contains(WebsiteAddress.Variable, error.Message);
    }

    [Fact]
    public void Listing_pages_are_built_under_the_site_root()
    {
        var site = WebsiteAddress.Parse("http://192.168.1.20:5000");
        Assert.Equal("http://192.168.1.20:5000/places/7/sign", new Uri(site, "places/7/sign").AbsoluteUri);
    }
}
