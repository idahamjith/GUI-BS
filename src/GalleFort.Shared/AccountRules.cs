using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;

namespace GalleFort.Shared;

/// <summary>
/// Password policy and hashing used by both visitor sign-in (API) and staff sign-in (WPF).
/// Follows the team's security report: 15 to 128 characters, no composition rules, ASP.NET Core
/// Identity's salted and versioned hash, and the same amount of work for unknown accounts.
/// </summary>
public static class Passwords
{
    public const int MinLength = 15;
    public const int MaxLength = 128;

    private static readonly PasswordHasher<User> Hasher = new();

    // A hash of a random secret. Checking a password against it for unknown accounts makes
    // "no such email" take as long as "wrong password", so timing does not reveal accounts.
    private static readonly string TimingHash =
        Hasher.HashPassword(new User(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));

    public static string? PolicyError(string? password) =>
        password is null || password.Length is < MinLength or > MaxLength
            ? $"Use a password of {MinLength} to {MaxLength} characters."
            : null;

    public static string Hash(User user, string password) => Hasher.HashPassword(user, password);

    /// <summary>
    /// True when <paramref name="user"/> is not null and the password matches its hash.
    /// <paramref name="rehash"/> is true when the stored hash uses older settings and should be replaced.
    /// </summary>
    public static bool Verify(User? user, string password, out bool rehash)
    {
        var result = Hasher.VerifyHashedPassword(user ?? new User(), user?.PasswordHash ?? TimingHash, password);
        rehash = result == PasswordVerificationResult.SuccessRehashNeeded;
        return user is not null && result != PasswordVerificationResult.Failed;
    }
}

/// <summary>Email rules shared by registration, staff accounts, enquiries and listing contacts.</summary>
public static class Emails
{
    public const int MaxLength = 254;

    public static string Normalize(string email) => email.Trim().ToUpperInvariant();

    public static bool IsValid(string? email)
    {
        var value = email?.Trim();
        return !string.IsNullOrEmpty(value) && value.Length <= MaxLength && new EmailAddressAttribute().IsValid(value);
    }
}
