using System.Windows.Input;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;
using Microsoft.EntityFrameworkCore;

namespace GalleFort.Admin.ViewModels;

/// <summary>
/// The main window's view model: sign-in, navigation between screens, the busy state that disables
/// commands, the notice bar, and the 15-minute inactivity sign-out from the security report.
/// </summary>
public sealed class ShellViewModel : ObservableObject, IAdminContext
{
    public static readonly TimeSpan IdleLimit = TimeSpan.FromMinutes(15);

    private readonly AdminServices services;
    private readonly Dictionary<string, ScreenViewModel> screens = [];
    private StaffSession? session;
    private ScreenViewModel? current;
    private bool busy;
    private string notice = "";
    private DateTime lastActivityUtc = DateTime.UtcNow;

    public ShellViewModel(AdminServices services)
    {
        this.services = services;
        SignInCommand = new RelayCommand(parameter => RunAsync(() => SignInAsync(parameter as string ?? "")), _ => !busy);
        SignOutCommand = new RelayCommand(_ => SignOut(""), _ => !busy && SignedIn);
        NavigateCommand = new RelayCommand(parameter => RunAsync(() => NavigateAsync((string)parameter!)),
            parameter => !busy && SignedIn && (parameter as string != "Staff" || IsAdministrator));
        RefreshCommand = new RelayCommand(_ => RunAsync(current!.LoadAsync), _ => !busy && current is not null);
    }

    public ICommand SignInCommand { get; }
    public ICommand SignOutCommand { get; }
    public ICommand NavigateCommand { get; }
    public ICommand RefreshCommand { get; }

    public string Email { get; set; } = "";
    public bool Busy => busy;
    public bool SignedIn => session is not null;
    public bool SignedOut => !SignedIn;
    public bool IsAdministrator => session?.Role == UserRole.Administrator;
    public string StaffName => session is null ? "" : $"{session.Email.ToLowerInvariant()} · {session.Role}";
    public StaffSession Session => session ?? throw new InvalidOperationException(StaleSignIn);
    public string Notice { get => notice; private set => Set(ref notice, value); }
    public ScreenViewModel? Current { get => current; private set => Set(ref current, value); }

    private const string StaleSignIn = "Sign in to continue.";

    public async Task RunAsync(Func<Task> operation)
    {
        SetBusy(true);
        Notice = "";
        try
        {
            await operation();
        }
        catch (StaffAccessException error)
        {
            SignOut(error.Message);
        }
        catch (InvalidOperationException error)
        {
            Notice = error.Message; // validation and workflow messages written for staff
        }
        catch (DbUpdateConcurrencyException)
        {
            Notice = "This listing changed. Refresh the list and reapply your edits.";
        }
        catch (Exception)
        {
            Notice = "The data store could not complete the operation. Check that the database is available and try again.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    public void Report(string message) => Notice = message;

    public void Navigate(string destination)
    {
        if (NavigateCommand.CanExecute(destination))
            NavigateCommand.Execute(destination);
    }

    /// <summary>Called by the window on any key or mouse input.</summary>
    public void RecordActivity() => lastActivityUtc = DateTime.UtcNow;

    /// <summary>Called by a timer in the window. Signs out after <see cref="IdleLimit"/> without input.</summary>
    public void CheckIdle()
    {
        if (SignedIn && !busy && DateTime.UtcNow - lastActivityUtc > IdleLimit)
            SignOut("You were signed out after 15 minutes without activity.");
    }

    private async Task SignInAsync(string password)
    {
        await services.Store.VerifyAsync();
        session = await services.Listings.SignInAsync(Email, password);
        if (session is null)
        {
            Notice = "The email or password did not match an active staff account.";
            return;
        }
        RecordActivity();
        screens.Clear();
        NotifySession();
        await NavigateAsync("Dashboard");
    }

    private void SignOut(string reason)
    {
        session = null;
        screens.Clear();
        Current = null;
        Notice = reason;
        NotifySession();
    }

    private async Task NavigateAsync(string destination)
    {
        if (!screens.TryGetValue(destination, out var screen))
            screens[destination] = screen = CreateScreen(destination);
        Current = screen;
        await screen.LoadAsync();
    }

    private ScreenViewModel CreateScreen(string destination) => destination switch
    {
        "Dashboard" => new DashboardViewModel(this, services.Listings),
        "Hotels" => new ListingManagerViewModel(this, services, ListingCategory.Hotel),
        "Attractions" => new ListingManagerViewModel(this, services, ListingCategory.Attraction),
        "Food" => new ListingManagerViewModel(this, services, ListingCategory.Food),
        "Reviews" => new ReviewModerationViewModel(this, services.Reviews),
        "Enquiries" => new EnquiriesViewModel(this, services.Listings),
        "Staff" => new StaffAccountsViewModel(this, services.Accounts, services.Dialogs),
        _ => throw new ArgumentOutOfRangeException(nameof(destination), destination, null)
    };

    private void SetBusy(bool value)
    {
        busy = value;
        Notify(nameof(Busy));
        CommandManager.InvalidateRequerySuggested();
    }

    private void NotifySession()
    {
        Notify(nameof(SignedIn));
        Notify(nameof(SignedOut));
        Notify(nameof(StaffName));
        Notify(nameof(IsAdministrator));
        CommandManager.InvalidateRequerySuggested();
    }
}
