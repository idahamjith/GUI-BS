namespace GalleFort.Shared;

public enum UserRole { Visitor, Editor, Administrator }

/// <summary>
/// One account table for everyone. Visitors register through the API; staff (Editor, Administrator)
/// are created in the WPF admin app. Emails are stored normalised (trimmed, upper-case) and unique.
/// </summary>
public sealed class User
{
    public int Id { get; set; }
    public string NormalizedEmail { get; set; } = "";

    /// <summary>Public alias shown next to reviews. Never the email address.</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>ASP.NET Core Identity PasswordHasher output (salted, versioned PBKDF2).</summary>
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsDisabled { get; set; }
}
