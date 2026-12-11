using System.Windows;
using System.Windows.Controls;
using GalleFort.Admin.ViewModels;

namespace GalleFort.Admin.Views;

public partial class LoginView : UserControl
{
    public LoginView() => InitializeComponent();

    /// <summary>
    /// PasswordBox cannot be data-bound (by design, so the password is not kept in a bindable string),
    /// so the password is handed to the command and the box is cleared straight away.
    /// </summary>
    private void SignIn(object sender, RoutedEventArgs e)
    {
        var shell = (ShellViewModel)DataContext;
        var password = Password.Password;
        Password.Clear();
        if (shell.SignInCommand.CanExecute(password))
            shell.SignInCommand.Execute(password);
    }
}
