using Microsoft.EntityFrameworkCore;

namespace GalleFort.Shared;

public sealed record AccountRow(int Id, string Email, string DisplayName, UserRole Role, bool IsDisabled);
public sealed record NewStaffAccount(string Email, string DisplayName, UserRole Role, string Password);

/// <summary>
/// Administrator-only account management: create staff, change a staff role, disable or enable any
/// account and reset a staff password. Kept separate from listing operations, as the Member 3 plan asks.
/// </summary>
public interface IStaffAccountService
{
    Task<IReadOnlyList<AccountRow>> ListAsync(StaffSession session);
    Task CreateAsync(StaffSession session, NewStaffAccount input);
    Task SetRoleAsync(StaffSession session, int userId, UserRole role);
    Task SetDisabledAsync(StaffSession session, int userId, bool disabled);
    Task ResetPasswordAsync(StaffSession session, int userId, string password);
}

public sealed class StaffAccounts(IDbContextFactory<AppDbContext> contexts, TimeProvider clock) : IStaffAccountService
{
    public async Task<IReadOnlyList<AccountRow>> ListAsync(StaffSession session)
    {
        await using var db = await contexts.CreateDbContextAsync();
        await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        return await db.Users.AsNoTracking()
            .OrderByDescending(user => user.Role).ThenBy(user => user.NormalizedEmail)
            .Select(user => new AccountRow(user.Id, user.NormalizedEmail, user.DisplayName, user.Role, user.IsDisabled))
            .Take(1000)
            .ToListAsync();
    }

    public async Task CreateAsync(StaffSession session, NewStaffAccount input)
    {
        if (!Emails.IsValid(input.Email))
            throw new InvalidOperationException("Enter a valid email address.");
        if (input.Role is not (UserRole.Editor or UserRole.Administrator))
            throw new InvalidOperationException("Choose the Editor or Administrator role.");
        if (input.DisplayName.Trim().Length > VisitorRules.MaxDisplayName)
            throw new InvalidOperationException($"Use a display name of {VisitorRules.MaxDisplayName} characters or fewer.");
        if (Passwords.PolicyError(input.Password) is { } passwordError)
            throw new InvalidOperationException(passwordError);

        await using var db = await contexts.CreateDbContextAsync();
        var actor = await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        var email = Emails.Normalize(input.Email);
        if (await db.Users.AnyAsync(user => user.NormalizedEmail == email))
            throw new InvalidOperationException("An account with this email already exists.");

        var user = new User { NormalizedEmail = email, DisplayName = input.DisplayName.Trim(), Role = input.Role };
        user.PasswordHash = Passwords.Hash(user, input.Password);
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        StaffGuard.Audit(db, clock, actor, "User", user.Id, null, "CreateStaff:" + input.Role);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task SetRoleAsync(StaffSession session, int userId, UserRole role)
    {
        if (role is not (UserRole.Editor or UserRole.Administrator))
            throw new InvalidOperationException("Choose the Editor or Administrator role.");

        await using var db = await contexts.CreateDbContextAsync();
        var actor = await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        var user = await FindAsync(db, userId);
        if (user.Role == UserRole.Visitor)
            throw new InvalidOperationException("Visitor accounts cannot become staff. Create a separate staff account.");
        if (user.Role == role)
            return;
        await ProtectLastAdministratorAsync(db, user);

        user.Role = role;
        StaffGuard.Audit(db, clock, actor, "User", user.Id, null, "SetRole:" + role);
        await db.SaveChangesAsync();
    }

    public async Task SetDisabledAsync(StaffSession session, int userId, bool disabled)
    {
        await using var db = await contexts.CreateDbContextAsync();
        var actor = await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        if (userId == actor.Id && disabled)
            throw new InvalidOperationException("You cannot disable your own account.");
        var user = await FindAsync(db, userId);
        if (user.IsDisabled == disabled)
            return;
        if (disabled)
            await ProtectLastAdministratorAsync(db, user);

        await using var transaction = await db.Database.BeginTransactionAsync();
        user.IsDisabled = disabled;
        if (disabled)
        {
            // Disabling ends the account's mobile sessions immediately.
            var now = clock.GetUtcNow().UtcDateTime;
            await db.VisitorSessions.Where(row => row.UserId == userId && row.RevokedAtUtc == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.RevokedAtUtc, now));
        }
        StaffGuard.Audit(db, clock, actor, "User", user.Id, null, disabled ? "Disable" : "Enable");
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task ResetPasswordAsync(StaffSession session, int userId, string password)
    {
        if (Passwords.PolicyError(password) is { } passwordError)
            throw new InvalidOperationException(passwordError);

        await using var db = await contexts.CreateDbContextAsync();
        var actor = await StaffGuard.RequireStaffAsync(db, session, administrator: true);
        var user = await FindAsync(db, userId);
        if (user.Role == UserRole.Visitor)
            throw new InvalidOperationException("Visitors reset their own passwords. Only staff passwords can be set here.");

        user.PasswordHash = Passwords.Hash(user, password);
        StaffGuard.Audit(db, clock, actor, "User", user.Id, null, "ResetPassword");
        await db.SaveChangesAsync();
    }

    private static async Task<User> FindAsync(AppDbContext db, int userId) =>
        await db.Users.SingleOrDefaultAsync(user => user.Id == userId)
        ?? throw new InvalidOperationException("This account no longer exists. Refresh the list.");

    /// <summary>Refuses a change that would leave no enabled administrator to manage the system.</summary>
    private static async Task ProtectLastAdministratorAsync(AppDbContext db, User changing)
    {
        if (changing.Role != UserRole.Administrator || changing.IsDisabled)
            return;
        var others = await db.Users.CountAsync(user =>
            user.Id != changing.Id && user.Role == UserRole.Administrator && !user.IsDisabled);
        if (others == 0)
            throw new InvalidOperationException("Keep at least one enabled administrator.");
    }
}
