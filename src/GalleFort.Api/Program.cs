using System.Security.Claims;
using System.Threading.RateLimiting;
using GalleFort.Api;
using GalleFort.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

// Entry point for the public website and the visitor API.
//   dotnet run --project src/GalleFort.Api -- --setup   creates/migrates the database and seeds demo data
//   dotnet run --project src/GalleFort.Api              serves the website and /api routes
var serviceArgs = args.Where(argument => argument != "--setup").ToArray();
var publishedSite = Path.Combine(AppContext.BaseDirectory, "wwwroot");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = serviceArgs,
    // A published build carries the website next to the executable: serve it from there wherever the app
    // is started from. During development (no wwwroot in bin) the default content root is kept.
    ContentRootPath = Directory.Exists(publishedSite) ? AppContext.BaseDirectory : null
});
var store = DataStore.FromEnvironment();

if (args.Contains("--setup"))
{
    await DemoSetup.RunAsync(store);
    Console.WriteLine($"Database ready at {store.DatabasePath}");
    Console.WriteLine($"Photos stored in {store.MediaDirectory}");
    return;
}

await store.VerifyAsync();
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 16 * 1024);

builder.Services.AddSingleton(store);
builder.Services.AddSingleton<IDbContextFactory<AppDbContext>>(store);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IListingQueryService, ListingQueries>();
builder.Services.AddScoped<IVisitorAccountService, VisitorAccounts>();
builder.Services.AddScoped<IVisitorActionService, VisitorActions>();
builder.Services.AddProblemDetails();

builder.Services.AddAuthentication(VisitorTokenHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, VisitorTokenHandler>(VisitorTokenHandler.SchemeName, null);
builder.Services.AddAuthorization();

builder.Services.AddRateLimiter(options =>
{
    // Limits proposed in the security report (section 10). Partitioned by client address, or by
    // visitor for review writes. Behind a reverse proxy, configure forwarded headers first.
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("enquiries", context => PerClient(context, 5, TimeSpan.FromMinutes(10)));
    options.AddPolicy("auth", context => PerClient(context, 10, TimeSpan.FromMinutes(1)));
    options.AddPolicy("reviews", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ClientKey(context),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10), QueueLimit = 0 }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var delay))
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(delay.TotalSeconds).ToString();
        await Results.Problem(statusCode: 429, title: "Too many requests. Please wait a few minutes and try again.")
            .ExecuteAsync(context.HttpContext);
    };
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    headers["Content-Security-Policy"] = "default-src 'self'; object-src 'none'; base-uri 'none'; " +
        "frame-ancestors 'none'; frame-src https://www.openstreetmap.org; form-action 'self'";
    if (context.Request.Path.StartsWithSegments("/api"))
        headers.CacheControl = "no-store";
    await next(context);
});
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapCatalogueEndpoints();
api.MapVisitorEndpoints();

// Website routes (React single-page app). Anything else returns 404.
app.MapFallbackToFile("/", "index.html");
app.MapFallbackToFile("/hotels", "index.html");
app.MapFallbackToFile("/attractions", "index.html");
app.MapFallbackToFile("/food", "index.html");
app.MapFallbackToFile("/places/{id:int}", "index.html");
app.MapFallbackToFile("/places/{id:int}/sign", "index.html"); // printable QR sign for the place
app.MapFallbackToFile("/contact", "index.html");
await app.RunAsync();

static string ClientKey(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "local";

static RateLimitPartition<string> PerClient(HttpContext context, int permits, TimeSpan window) =>
    RateLimitPartition.GetFixedWindowLimiter(ClientKey(context),
        _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 });

/// <summary>Exposed so the integration tests can host the API in memory.</summary>
public partial class Program;
