using GalleFort.Shared;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Api;

/// <summary>Anonymous routes used by the website and the Android app: browse, detail, photos and enquiries.</summary>
internal static class CatalogueEndpoints
{
    internal static void MapCatalogueEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/listings", BrowseAsync);
        api.MapGet("/listings/{id:int}", DetailAsync);
        api.MapGet("/photos/{id:int}", PhotoAsync);
        api.MapPost("/enquiries", EnquiryAsync).RequireRateLimiting("enquiries");
    }

    private static async Task<IResult> BrowseAsync([AsParameters] BrowseFilter filter, IListingQueryService catalogue,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (filter.Category is { } category && !ListingQueries.Categories.ContainsKey(category))
            errors["category"] = ["Choose hotel, attraction or food."];
        if (filter.Q?.Length > 80)
            errors["q"] = ["Use 80 characters or fewer."];
        if (filter.MinPrice < 0 || filter.MaxPrice < 0 || filter.MinPrice > filter.MaxPrice)
            errors["minPrice"] = ["Enter a non-negative price range in LKR."];
        if (filter.MinRating is double rating && (!double.IsFinite(rating) || rating < 1 || rating > 5))
            errors["minRating"] = ["Enter a rating from 1 to 5."];
        if (filter.Diet is { } diet && !ListingRules.DietTags.Contains(diet))
            errors["diet"] = ["Choose vegetarian, vegan or halal."];
        if (filter.Page is < 1 or > 10_000)
            errors["page"] = ["Enter a page from 1 to 10000."];
        if (filter.PageSize is < 1 or > 50)
            errors["pageSize"] = ["Enter a page size from 1 to 50."];

        return errors.Count > 0
            ? Results.ValidationProblem(errors)
            : Results.Ok(await catalogue.BrowseAsync(filter, cancellationToken));
    }

    private static async Task<IResult> DetailAsync(int id, IListingQueryService catalogue, CancellationToken cancellationToken)
    {
        var listing = await catalogue.DetailAsync(id, cancellationToken);
        return listing is null ? Results.NotFound() : Results.Ok(listing);
    }

    /// <summary>Serves a photo only while its listing is published; the path comes from the database, never the URL.</summary>
    private static async Task<IResult> PhotoAsync(int id, IListingQueryService catalogue, DataStore paths,
        CancellationToken cancellationToken)
    {
        var name = await catalogue.PhotoNameAsync(id, cancellationToken);
        if (name is null || name != Path.GetFileName(name) || Path.GetExtension(name) != ".jpg")
            return Results.NotFound();

        var path = Path.Combine(paths.MediaDirectory, name);
        return File.Exists(path) ? Results.File(path, "image/jpeg") : Results.NotFound();
    }

    private static async Task<IResult> EnquiryAsync(EnquiryRequest input, IDbContextFactory<AppDbContext> factory,
        TimeProvider clock, CancellationToken cancellationToken)
    {
        var name = input.Name?.Trim();
        var email = input.Email?.Trim();
        var message = input.Message?.Trim();
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrEmpty(name) || name.Length > 120)
            errors["name"] = ["Enter a name of up to 120 characters."];
        if (!Emails.IsValid(email))
            errors["email"] = ["Enter a valid email address."];
        if (string.IsNullOrEmpty(message) || message.Length > 2_000)
            errors["message"] = ["Enter a message of up to 2,000 characters."];

        if (errors.Count != 0)
            return Results.ValidationProblem(errors);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.Enquiries.Add(new Enquiry { Name = name!, Email = email!, Message = message!, CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
        await db.SaveChangesAsync(cancellationToken);
        return Results.StatusCode(StatusCodes.Status201Created);
    }
}
