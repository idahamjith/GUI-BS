using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GalleFort.Admin.ViewModels;

namespace GalleFort.Admin.Views;

public partial class StaffAccountsView : UserControl
{
    public StaffAccountsView() => InitializeComponent();

    private StaffAccountsViewModel Model => (StaffAccountsViewModel)DataContext;

    // PasswordBox values cannot be bound, so they are passed to the commands and cleared at once.
    private void Create_Click(object sender, RoutedEventArgs e) => Send(Model.CreateCommand, NewPassword);

    private void ResetPassword_Click(object sender, RoutedEventArgs e) => Send(Model.ResetPasswordCommand, ResetPassword);

    private static void Send(ICommand command, PasswordBox box)
    {
        var password = box.Password;
        box.Clear();
        if (command.CanExecute(password))
            command.Execute(password);
    }
}
