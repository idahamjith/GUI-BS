using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GalleFort.Shared;

namespace GalleFort.Tests;

/// <summary>Visitor registration, login and logout (the Android app's account routes).</summary>
public sealed class AuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task Register_returns_token_and_duplicate_email_conflicts()
    {
        var email = $"new-{Guid.NewGuid():N}@example.test";
        var first = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "a-long-visitor-passphrase" });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var token = await first.Content.ReadFromJsonAsync<VisitorToken>();
        Assert.False(string.IsNullOrEmpty(token!.AccessToken));
        Assert.True(token.ExpiresAtUtc > DateTime.UtcNow);

        var again = await client.PostAsJsonAsync("/api/auth/register", new { email = email.ToUpperInvariant(), password = "a-long-visitor-passphrase" });
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Register_rejects_short_password_and_bad_email()
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "nope", password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"email\"", body);
        Assert.Contains("\"password\"", body);
    }

    [Fact]
    public async Task Login_accepts_visitor_and_rejects_wrong_password_and_staff_with_same_message()
    {
        var ok = await client.PostAsJsonAsync("/api/auth/login",
            new { email = TestDatabase.VisitorEmail, password = TestDatabase.VisitorPassword });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = TestDatabase.VisitorEmail, password = "wrong-password-123" });
        var staff = await client.PostAsJsonAsync("/api/auth/login",
            new { email = TestDatabase.AdminEmail, password = TestDatabase.AdminPassword });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, staff.StatusCode); // staff never sign in through the public API

        // Identical messages, so a caller cannot tell which emails exist.
        Assert.Contains("The email or password is incorrect.", await wrong.Content.ReadAsStringAsync());
        Assert.Contains("The email or password is incorrect.", await staff.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Logout_revokes_the_token()
    {
        var visitor = await factory.SignedInVisitorAsync();
        Assert.Equal(HttpStatusCode.OK, (await visitor.GetAsync("/api/favourites")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsync("/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/favourites")).StatusCode);
    }
}

/// <summary>Favourites and reviews for a signed-in visitor.</summary>
public sealed class VisitorActionApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Protected_routes_require_a_valid_token()
    {
        var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/favourites")).StatusCode);

        anonymous.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "made-up-token-made-up-token");
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/favourites")).StatusCode);
    }

    [Fact]
    public async Task Favourites_are_idempotent_and_limited_to_public_listings()
    {
        var visitor = await factory.SignedInVisitorAsync();
        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PutAsync("/api/favourites/5", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await visitor.PutAsync("/api/favourites/5", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.PutAsync("/api/favourites/19", null)).StatusCode); // draft

        var saved = await visitor.GetFromJsonAsync<List<ListingSummary>>("/api/favourites");
        Assert.Equal(new[] { 5 }, saved!.Select(item => item.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await visitor.DeleteAsync("/api/favourites/5")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await visitor.DeleteAsync("/api/favourites/5")).StatusCode);
        Assert.Empty((await visitor.GetFromJsonAsync<List<ListingSummary>>("/api/favourites"))!);
    }

    [Fact]
    public async Task Review_is_pending_unique_and_validated()
    {
        var visitor = await factory.SignedInVisitorAsync();
        var created = await visitor.PostAsJsonAsync("/api/listings/7/reviews", new { rating = 5, comment = "Lovely walk at sunset." });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var duplicate = await visitor.PostAsJsonAsync("/api/listings/7/reviews", new { rating = 4, comment = "Second try." });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var invalid = await visitor.PostAsJsonAsync("/api/listings/7/reviews", new { rating = 9, comment = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        var hidden = await visitor.PostAsJsonAsync("/api/listings/19/reviews", new { rating = 3, comment = "Draft listing." });
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        // Pending reviews stay private until an administrator publishes them.
        var detail = await factory.CreateClient().GetFromJsonAsync<ListingDetail>("/api/listings/7");
        Assert.DoesNotContain(detail!.Reviews, review => review.Comment == "Lovely walk at sunset.");
    }
}
