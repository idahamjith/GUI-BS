using System.Windows;
using System.Windows.Threading;
using GalleFort.Admin.Infrastructure;
using GalleFort.Admin.ViewModels;
using GalleFort.Shared;

namespace GalleFort.Admin;

/// <summary>Composition root: builds the shared services and the main window.</summary>
public partial class App : Application
{
    private async void OnStartup(object sender, StartupEventArgs e)
    {
        DataStore store;
        Uri website;
        try
        {
            // Same paths and schema check as the API, so both apps are known to share one database.
            store = DataStore.FromEnvironment();
            website = WebsiteAddress.FromEnvironment();
            await store.VerifyAsync();
        }
        catch (InvalidOperationException error)
        {
            MessageBox.Show(error.Message, "Galle Fort Tourism — configuration", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        var shell = new ShellViewModel(AdminServices.Create(store, new DialogService(), website));
        MainWindow = new MainWindow(shell);
        MainWindow.Show();
    }

    /// <summary>Last line of defence: report an unexpected UI error instead of closing the app.</summary>
    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show("Something went wrong in the admin app. Your last action may not have completed; refresh and try again.",
            "Galle Fort Tourism", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
