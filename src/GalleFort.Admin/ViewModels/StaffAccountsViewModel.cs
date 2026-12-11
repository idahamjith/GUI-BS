using System.Windows.Input;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>
/// Administrator-only account management. Passwords come from PasswordBox controls through the
/// command parameter, because WPF deliberately does not allow binding a PasswordBox's text.
/// </summary>
public sealed class StaffAccountsViewModel : ScreenViewModel
{
    public static IReadOnlyList<UserRole> StaffRoles { get; } = [UserRole.Editor, UserRole.Administrator];

    private readonly IStaffAccountService accounts;
    private readonly IDialogService dialogs;
    private IReadOnlyList<AccountRow> rows = [];
    private AccountRow? selected;
    private readonly int selfId;

    public StaffAccountsViewModel(IAdminContext context, IStaffAccountService accounts, IDialogService dialogs) : base(context)
    {
        this.accounts = accounts;
        this.dialogs = dialogs;
        selfId = context.Session.UserId; // screens are created after sign-in and dropped at sign-out
        CreateCommand = new RelayCommand(parameter => Context.RunAsync(() => CreateAsync(parameter as string ?? "")), _ => Idle);
        SetRoleCommand = new RelayCommand(parameter => Context.RunAsync(() => SetRoleAsync(Enum.Parse<UserRole>((string)parameter!))),
            parameter => Idle && selected is { Role: not UserRole.Visitor } && selected.Role.ToString() != parameter as string);
        DisableCommand = new RelayCommand(_ => Context.RunAsync(() => SetDisabledAsync(true)),
            _ => Idle && selected is { IsDisabled: false } && selected.Id != selfId);
        EnableCommand = new RelayCommand(_ => Context.RunAsync(() => SetDisabledAsync(false)),
            _ => Idle && selected is { IsDisabled: true });
        ResetPasswordCommand = new RelayCommand(parameter => Context.RunAsync(() => ResetPasswordAsync(parameter as string ?? "")),
            _ => Idle && selected is { Role: not UserRole.Visitor });
    }

    public override string Title => "Staff accounts";
    public ICommand CreateCommand { get; }
    public ICommand SetRoleCommand { get; }
    public ICommand DisableCommand { get; }
    public ICommand EnableCommand { get; }
    public ICommand ResetPasswordCommand { get; }

    public string NewEmail { get; set; } = "";
    public string NewDisplayName { get; set; } = "";
    public UserRole NewRole { get; set; } = UserRole.Editor;
    public string PasswordRule => $"Passwords need {Passwords.MinLength} to {Passwords.MaxLength} characters. Long passphrases work well.";

    public IReadOnlyList<AccountRow> Rows { get => rows; private set => Set(ref rows, value); }

    public AccountRow? Selected
    {
        get => selected;
        set { if (Set(ref selected, value)) CommandManager.InvalidateRequerySuggested(); }
    }

    public override async Task LoadAsync()
    {
        var keep = selected?.Id;
        Rows = await accounts.ListAsync(Context.Session);
        Selected = Rows.FirstOrDefault(row => row.Id == keep);
    }

    private async Task CreateAsync(string password)
    {
        await accounts.CreateAsync(Context.Session, new NewStaffAccount(NewEmail, NewDisplayName, NewRole, password));
        var created = NewEmail.Trim();
        NewEmail = NewDisplayName = "";
        Notify(nameof(NewEmail));
        Notify(nameof(NewDisplayName));
        await LoadAsync();
        Context.Report($"Staff account created for {created}. Share the password with them in person.");
    }

    private async Task SetRoleAsync(UserRole role)
    {
        await accounts.SetRoleAsync(Context.Session, selected!.Id, role);
        await LoadAsync();
        Context.Report($"Role changed to {role}.");
    }

    private async Task SetDisabledAsync(bool disabled)
    {
        var account = selected!;
        if (disabled && !dialogs.Confirm("Disable account",
                $"Disable {account.Email.ToLowerInvariant()}? They will be signed out and cannot sign in until enabled again."))
            return;
        await accounts.SetDisabledAsync(Context.Session, account.Id, disabled);
        await LoadAsync();
        Context.Report(disabled ? "Account disabled." : "Account enabled.");
    }

    private async Task ResetPasswordAsync(string password)
    {
        await accounts.ResetPasswordAsync(Context.Session, selected!.Id, password);
        Context.Report("Password changed. Share it with the staff member in person.");
    }
}
