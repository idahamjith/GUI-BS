using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace GalleFort.Admin.Infrastructure;

/// <summary>
/// Windows dialogs and the web browser behind an interface, so view models stay free of UI types and can be tested
/// with a fake that answers automatically.
/// </summary>
public interface IDialogService
{
    bool Confirm(string title, string message);
    string? ChooseImageFile();

    /// <summary>Opens a web address in the default browser.</summary>
    void OpenInBrowser(Uri address);
}

public sealed class DialogService : IDialogService
{
    public bool Confirm(string title, string message) =>
        MessageBox.Show(Application.Current.MainWindow!, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
            == MessageBoxResult.Yes;

    public string? ChooseImageFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a photo",
            Filter = "JPEG or PNG images (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png",
            CheckFileExists = true
        };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public void OpenInBrowser(Uri address)
    {
        // Only http(s) addresses built by the app reach here, so the shell never runs a file or program.
        if (address.Scheme is not ("http" or "https"))
            throw new ArgumentException("Only web addresses can be opened.", nameof(address));
        Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    }
}
