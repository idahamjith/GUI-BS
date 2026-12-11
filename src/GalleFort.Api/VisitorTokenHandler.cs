using System.Security.Claims;
using System.Text.Encodings.Web;
using GalleFort.Shared;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace GalleFort.Api;

/// <summary>
/// Authenticates "Authorization: Bearer &lt;token&gt;" against the VisitorSessions table on every request.
/// A revoked, expired or disabled session fails immediately; there is no token caching.
/// </summary>
internal sealed class VisitorTokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IVisitorAccountService accounts)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "VisitorToken";

    internal static string? ReadToken(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? header["Bearer ".Length..].Trim() : null;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (ReadToken(Request) is not { Length: > 0 } token)
            return AuthenticateResult.NoResult();

        var userId = await accounts.ValidateAsync(token, Context.RequestAborted);
        if (userId is null)
            return AuthenticateResult.Fail("The session is missing, expired or revoked.");

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())], SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
            title: "Sign in again to continue.").ExecuteAsync(Context);
    }
}
