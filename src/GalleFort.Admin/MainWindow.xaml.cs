using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using GalleFort.Admin.ViewModels;

namespace GalleFort.Admin;

/// <summary>
/// Shell window. Code-behind only forwards input activity and a timer tick to the view model for the
/// inactivity sign-out; all decisions stay in <see cref="ShellViewModel"/>.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ShellViewModel shell;
    private readonly DispatcherTimer idleTimer = new() { Interval = TimeSpan.FromSeconds(30) };

    public MainWindow(ShellViewModel shell)
    {
        InitializeComponent();
        DataContext = this.shell = shell;
        idleTimer.Tick += (_, _) => shell.CheckIdle();
        idleTimer.Start();
        Closed += (_, _) => idleTimer.Stop();
    }

    private void OnActivity(object sender, InputEventArgs e) => shell.RecordActivity();
}
