using System.Net.Http.Headers;
using System.Net.Http.Json;
using GalleFort.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace GalleFort.Tests;

/// <summary>Hosts the real API in memory against the shared test database. Each instance has its own rate limits.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    static ApiFactory() => _ = TestDatabase.Store; // seed before Program reads the environment

    /// <summary>Registers a fresh visitor and returns a client that sends its bearer token.</summary>
    public async Task<HttpClient> SignedInVisitorAsync()
    {
        var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            email = $"visitor-{Guid.NewGuid():N}@example.test",
            password = "a-long-visitor-passphrase",
            displayName = "Test visitor"
        });
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<VisitorToken>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }
}

/// <summary>An API host whose clock is fixed, for the "open now" filter.</summary>
public sealed class FixedClockApiFactory : ApiFactory
{
    public FixedTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 9, 19, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
}

public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;
    public override DateTimeOffset GetUtcNow() => Now;
}
