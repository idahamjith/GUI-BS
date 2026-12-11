using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

/// <summary>The signed-in staff member, held in WPF process memory only.</summary>
public sealed record StaffSession(int UserId, string Email, UserRole Role);

/// <summary>
/// Thrown when the signed-in staff account was disabled, removed or had its role changed.
/// The admin app reacts by signing the user out.
/// </summary>
public sealed class StaffAccessException()
    : InvalidOperationException("Your staff access has changed. Sign out and sign in again.");

/// <summary>
/// Permission and audit helpers used by every staff service. Each service method re-reads the staff
/// account from the database, so a disabled or demoted account loses access on its next action,
/// not only at its next sign-in.
/// </summary>
internal static class StaffGuard
{
    internal const string StaleListing = "This listing changed. Refresh the list and reapply your edits.";

    internal static bool IsStaff(User user) =>
        !user.IsDisabled && user.Role is UserRole.Administrator or UserRole.Editor;

    internal static async Task<User> RequireStaffAsync(AppDbContext db, StaffSession session, bool administrator = false)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(row => row.Id == session.UserId);
        if (user is null || !IsStaff(user) || user.Role != session.Role)
            throw new StaffAccessException();
        if (administrator && user.Role != UserRole.Administrator)
            throw new InvalidOperationException("This action requires an administrator.");
        return user;
    }

    /// <summary>Loads an active listing for change and rejects it if someone else saved it first.</summary>
    internal static async Task<Listing> LoadListingAsync(AppDbContext db, int id, Guid version)
    {
        var row = await db.Listings.SingleOrDefaultAsync(row => row.Id == id && row.DeletedAtUtc == null);
        if (row is null || row.Version != version)
            throw new InvalidOperationException(StaleListing);
        return row;
    }

    /// <summary>Editors may change drafts only; administrators may change any active listing.</summary>
    internal static void RequireCanEdit(User user, Listing listing)
    {
        if (user.Role == UserRole.Editor && listing.Status != ListingStatus.Draft)
            throw new InvalidOperationException("Editors can change drafts only.");
    }

    internal static void Audit(AppDbContext db, TimeProvider clock, User actor, string targetType, int targetId,
        int? listingId, string action) =>
        db.AuditEvents.Add(new AuditEvent
        {
            ActorId = actor.Id, TargetType = targetType, TargetId = targetId, ListingId = listingId,
            Action = action, CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
}
