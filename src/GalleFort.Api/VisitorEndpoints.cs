using System.Security.Claims;
using GalleFort.Shared;

namespace GalleFort.Api;

/// <summary>
/// Visitor account routes for the Android app (Member 2 contract): register, login, logout,
/// favourites and review submission. Protected routes take the user ID from the bearer session only.
/// </summary>
internal static class VisitorEndpoints
{
    internal static void MapVisitorEndpoints(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth");
        auth.MapPost("/register", RegisterAsync).RequireRateLimiting("auth");
        auth.MapPost("/login", LoginAsync).RequireRateLimiting("auth");
        auth.MapPost("/logout", LogoutAsync).RequireAuthorization();

        var favourites = api.MapGroup("/favourites").RequireAuthorization();
        favourites.MapGet("/", FavouritesAsync);
        favourites.MapPut("/{id:int}", SaveFavouriteAsync);
        favourites.MapDelete("/{id:int}", RemoveFavouriteAsync);

        api.MapPost("/listings/{id:int}/reviews", ReviewAsync).RequireAuthorization().RequireRateLimiting("reviews");
    }

    private static async Task<IResult> RegisterAsync(VisitorRegistration input, IVisitorAccountService accounts,
        CancellationToken cancellationToken)
    {
        var errors = VisitorRules.RegistrationErrors(input);
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        var token = await accounts.RegisterAsync(input, cancellationToken);
        return token is null
            ? Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "An account with this email already exists. Sign in instead.")
            : Results.Json(token, statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> LoginAsync(VisitorCredentials input, IVisitorAccountService accounts,
        CancellationToken cancellationToken)
    {
        var token = await accounts.SignInAsync(input, cancellationToken);
        // One generic message for every failure, so the response does not reveal which emails exist.
        return token is null
            ? Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "The email or password is incorrect.")
            : Results.Ok(token);
    }

    private static async Task<IResult> LogoutAsync(HttpRequest request, IVisitorAccountService accounts,
        CancellationToken cancellationToken)
    {
        await accounts.RevokeAsync(VisitorTokenHandler.ReadToken(request)!, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> FavouritesAsync(ClaimsPrincipal user, IVisitorActionService visitors,
        CancellationToken cancellationToken) =>
        Results.Ok(await visitors.FavouritesAsync(UserId(user), cancellationToken));

    private static async Task<IResult> SaveFavouriteAsync(int id, ClaimsPrincipal user, IVisitorActionService visitors,
        CancellationToken cancellationToken) =>
        await visitors.SaveFavouriteAsync(UserId(user), id, cancellationToken) ? Results.NoContent() : Results.NotFound();

    private static async Task<IResult> RemoveFavouriteAsync(int id, ClaimsPrincipal user, IVisitorActionService visitors,
        CancellationToken cancellationToken)
    {
        await visitors.RemoveFavouriteAsync(UserId(user), id, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> ReviewAsync(int id, ReviewInput input, ClaimsPrincipal user,
        IVisitorActionService visitors, CancellationToken cancellationToken)
    {
        var errors = VisitorRules.ReviewErrors(input);
        if (errors.Count > 0)
            return Results.ValidationProblem(errors);

        return await visitors.SubmitReviewAsync(UserId(user), id, input, cancellationToken) switch
        {
            ReviewOutcome.Created => Results.Json(new { status = "pending" }, statusCode: StatusCodes.Status201Created),
            ReviewOutcome.AlreadyReviewed => Results.Problem(statusCode: StatusCodes.Status409Conflict,
                title: "You have already reviewed this place."),
            _ => Results.NotFound()
        };
    }

    private static int UserId(ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
}
