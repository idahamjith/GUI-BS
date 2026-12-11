using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

/// <summary>Visitor registration, sign-in and bearer sessions for the Android app (via the API).</summary>
public interface IVisitorAccountService
{
    /// <summary>Creates a Visitor account and signs it in. Returns null if the email is already registered.</summary>
    Task<VisitorToken?> RegisterAsync(VisitorRegistration input, CancellationToken cancellationToken);

    /// <summary>Returns a new session for a valid, active visitor; null for any failure.</summary>
    Task<VisitorToken?> SignInAsync(VisitorCredentials input, CancellationToken cancellationToken);

    /// <summary>Returns the visitor's user ID for a live session token, or null.</summary>
    Task<int?> ValidateAsync(string token, CancellationToken cancellationToken);

    Task RevokeAsync(string token, CancellationToken cancellationToken);
}

/// <summary>Field validation for visitor input, shared by the API (400 responses) and the services.</summary>
public static class VisitorRules
{
    public const int MaxDisplayName = 40;

    public static Dictionary<string, string[]> RegistrationErrors(VisitorRegistration input)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Emails.IsValid(input.Email))
            errors["email"] = ["Enter a valid email address."];
        if (Passwords.PolicyError(input.Password) is { } passwordError)
            errors["password"] = [passwordError];
        if (input.DisplayName?.Trim().Length > MaxDisplayName)
            errors["displayName"] = [$"Use {MaxDisplayName} characters or fewer."];
        return errors;
    }

    public static Dictionary<string, string[]> ReviewErrors(ReviewInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if (input.Rating is not (>= 1 and <= 5))
            errors["rating"] = ["Choose a rating from 1 to 5."];
        if (input.Comment?.Trim() is not { Length: >= 1 and <= Review.MaxCommentLength })
            errors["comment"] = [$"Write a comment of 1 to {Review.MaxCommentLength:N0} characters."];
        return errors;
    }
}

public sealed class VisitorAccounts(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IVisitorAccountService
{
    /// <summary>Absolute session lifetime from the security report; there are no refresh tokens.</summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(45);

    public async Task<VisitorToken?> RegisterAsync(VisitorRegistration input, CancellationToken cancellationToken)
    {
        if (VisitorRules.RegistrationErrors(input).Count > 0)
            throw new ArgumentException("Invalid registration.", nameof(input));

        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var email = Emails.Normalize(input.Email!);
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == email, cancellationToken))
            return null;

        // Registration always creates a Visitor. Staff accounts are only created in the WPF app.
        var user = new User { NormalizedEmail = email, DisplayName = input.DisplayName?.Trim() ?? "", Role = UserRole.Visitor };
        user.PasswordHash = Passwords.Hash(user, input.Password!);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The unique email index rejected it: a concurrent request registered the same email.
            return null;
        }
        return await StartSessionAsync(db, user.Id, cancellationToken);
    }

    public async Task<VisitorToken?> SignInAsync(VisitorCredentials input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input.Email) || input.Email.Length > Emails.MaxLength ||
            input.Password is not { Length: >= 1 and <= Passwords.MaxLength })
            return null;

        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var email = Emails.Normalize(input.Email);
        var user = await db.Users.SingleOrDefaultAsync(row => row.NormalizedEmail == email, cancellationToken);

        // Staff accounts cannot sign in through the public API.
        var visitor = user is { Role: UserRole.Visitor, IsDisabled: false } ? user : null;
        if (!Passwords.Verify(visitor, input.Password, out var rehash))
            return null;
        if (rehash)
            visitor!.PasswordHash = Passwords.Hash(visitor, input.Password);

        var now = clock.GetUtcNow().UtcDateTime;
        await db.VisitorSessions.Where(session => session.UserId == visitor!.Id && session.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);
        return await StartSessionAsync(db, visitor!.Id, cancellationToken);
    }

    public async Task<int?> ValidateAsync(string token, CancellationToken cancellationToken)
    {
        if (token.Length is < 20 or > 100)
            return null;

        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var hash = Digest(token);
        var now = clock.GetUtcNow().UtcDateTime;
        return await db.VisitorSessions
            .Where(session => session.TokenHash == hash && session.RevokedAtUtc == null && session.ExpiresAtUtc > now)
            .Join(db.Users, session => session.UserId, user => user.Id, (session, user) => user)
            .Where(user => user.Role == UserRole.Visitor && !user.IsDisabled)
            .Select(user => (int?)user.Id)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task RevokeAsync(string token, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        var hash = Digest(token);
        var now = clock.GetUtcNow().UtcDateTime;
        await db.VisitorSessions.Where(session => session.TokenHash == hash && session.RevokedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.RevokedAtUtc, now), cancellationToken);
    }

    private async Task<VisitorToken> StartSessionAsync(AppDbContext db, int userId, CancellationToken cancellationToken)
    {
        // 32 random bytes from the OS CSPRNG, sent as URL-safe Base64. Only the digest is stored.
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow().UtcDateTime;
        var session = new VisitorSession
        {
            UserId = userId, TokenHash = Digest(token), CreatedAtUtc = now, ExpiresAtUtc = now + SessionLifetime
        };
        db.VisitorSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return new VisitorToken(token, session.ExpiresAtUtc);
    }

    private static byte[] Digest(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
