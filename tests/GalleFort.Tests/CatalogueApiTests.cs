using System.Net;
using System.Net.Http.Json;
using GalleFort.Shared;

namespace GalleFort.Tests;

/// <summary>Public catalogue routes used by the website and the Android app.</summary>
public sealed class CatalogueApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Browse_returns_only_published_listings()
    {
        var page = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?pageSize=50");
        var ids = page!.Items.Select(item => item.Id).ToList();

        Assert.Contains(1, ids);  // published attraction
        Assert.DoesNotContain(18, ids); // pending bakery
        Assert.DoesNotContain(19, ids); // draft homestay
    }

    [Fact]
    public async Task Browse_filters_by_category_diet_and_featured()
    {
        var halal = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?category=food&diet=halal");
        Assert.All(halal!.Items, item => Assert.Equal("food", item.Category));
        Assert.Contains(halal.Items, item => item.Id == 14);
        Assert.DoesNotContain(halal.Items, item => item.Id == 3); // vegetarian/vegan only

        var featured = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?featured=true&pageSize=50");
        Assert.All(featured!.Items, item => Assert.True(item.IsFeatured));
    }

    [Fact]
    public async Task Browse_price_filter_matches_overlapping_ranges()
    {
        // Rampart Courtyard Stay costs 11,500–19,500 LKR: it overlaps 15,000–16,000 but not 20,000+.
        var overlapping = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?category=hotel&minPrice=15000&maxPrice=16000");
        Assert.Contains(overlapping!.Items, item => item.Id == 2);
        var above = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?category=hotel&minPrice=20000");
        Assert.DoesNotContain(above!.Items, item => item.Id == 2);
    }

    [Fact]
    public async Task Browse_rejects_invalid_filters_with_field_errors()
    {
        var response = await client.GetAsync("/api/listings?category=castle&minRating=9");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"category\"", body);
        Assert.Contains("\"minRating\"", body);
    }

    [Fact]
    public async Task Detail_shows_published_reviews_with_alias_only()
    {
        var detail = await client.GetFromJsonAsync<ListingDetail>("/api/listings/1");
        Assert.NotNull(detail);
        Assert.NotEmpty(detail.Photos);
        Assert.NotEmpty(detail.Reviews);
        Assert.All(detail.Reviews, review => Assert.DoesNotContain("@", review.Author));
        Assert.All(detail.Reviews, review => Assert.Equal(DateTimeKind.Utc, review.CreatedAtUtc.Kind)); // sent with "Z"
        Assert.DoesNotContain(detail.Reviews, review => review.Comment.Contains("Waiting for moderation"));
    }

    [Theory]
    [InlineData(18)] // pending
    [InlineData(19)] // draft
    [InlineData(999_999)] // missing
    public async Task Detail_of_unpublished_or_missing_listing_is_404(int id)
    {
        var response = await client.GetAsync($"/api/listings/{id}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Photo_of_published_listing_is_served_as_jpeg()
    {
        var detail = await client.GetFromJsonAsync<ListingDetail>("/api/listings/1");
        var response = await client.GetAsync(detail!.Photos[0].Url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Enquiry_is_accepted_and_invalid_fields_are_reported()
    {
        var ok = await client.PostAsJsonAsync("/api/enquiries",
            new { name = "Test sender", email = "sender@example.test", message = "Is the lighthouse open on Sundays?" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);

        var bad = await client.PostAsJsonAsync("/api/enquiries", new { name = "", email = "not-an-email", message = "" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = await bad.Content.ReadAsStringAsync();
        Assert.Contains("\"email\"", body);
        Assert.Contains("\"message\"", body);
    }
}

/// <summary>The "open now" filter in Galle time (UTC+05:30), including an overnight opening interval.</summary>
public sealed class OpenNowApiTests(FixedClockApiFactory factory) : IClassFixture<FixedClockApiFactory>
{
    [Fact]
    public async Task Open_now_uses_Galle_time_and_handles_overnight_hours()
    {
        var client = factory.CreateClient();

        // 19:00 UTC is 00:30 in Galle: only the night-market stall (18:00–01:00) is open.
        factory.Clock.Now = new DateTimeOffset(2026, 12, 9, 19, 0, 0, TimeSpan.Zero);
        var late = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?category=food&openNow=true");
        Assert.Contains(late!.Items, item => item.Id == 16);
        Assert.DoesNotContain(late.Items, item => item.Id == 3);

        // 06:00 UTC is 11:30 in Galle: Pedlar Street Kitchen (11:00–21:00) is open, the night market is not.
        factory.Clock.Now = new DateTimeOffset(2026, 12, 9, 6, 0, 0, TimeSpan.Zero);
        var midday = await client.GetFromJsonAsync<PageResult<ListingSummary>>("/api/listings?category=food&openNow=true");
        Assert.Contains(midday!.Items, item => item.Id == 3);
        Assert.DoesNotContain(midday.Items, item => item.Id == 16);
    }
}

/// <summary>Enquiry flooding is limited to 5 per 10 minutes per client, with Retry-After.</summary>
public sealed class RateLimitTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Sixth_enquiry_in_ten_minutes_is_rejected_with_retry_after()
    {
        var client = factory.CreateClient();
        var enquiry = new { name = "Rate test", email = "rate@example.test", message = "Testing the limit." };
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/api/enquiries", enquiry)).StatusCode);

        var limited = await client.PostAsJsonAsync("/api/enquiries", enquiry);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.True(limited.Headers.RetryAfter is not null);
    }
}
