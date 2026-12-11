using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>The shared-library services the admin app uses, created once in App.xaml.cs.</summary>
public sealed record AdminServices(
    DataStore Store,
    IStaffListingService Listings,
    IReviewModerationService Reviews,
    IStaffAccountService Accounts,
    IPhotoLibrary Photos,
    IDialogService Dialogs,
    Uri Website)
{
    public static AdminServices Create(DataStore store, IDialogService dialogs, Uri website)
    {
        var clock = TimeProvider.System;
        return new AdminServices(store,
            new StaffCatalogue(store, clock),
            new ReviewModeration(store, clock),
            new StaffAccounts(store, clock),
            new PhotoLibrary(store, new WpfImageSanitizer(), clock),
            dialogs,
            website);
    }
}

/// <summary>What a screen view model may ask of the shell: who is signed in, and run an operation.</summary>
public interface IAdminContext
{
    StaffSession Session { get; }
    bool IsAdministrator { get; }
    bool Busy { get; }

    /// <summary>Runs a data operation with the busy state set and turns failures into a readable notice.</summary>
    Task RunAsync(Func<Task> operation);

    /// <summary>Shows a status message in the notice bar (read out by screen readers).</summary>
    void Report(string message);

    void Navigate(string destination);
}
