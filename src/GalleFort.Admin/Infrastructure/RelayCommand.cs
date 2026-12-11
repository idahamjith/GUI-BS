using System.Windows.Input;

namespace GalleFort.Admin.Infrastructure;

/// <summary>
/// ICommand for view models. WPF re-checks CanExecute whenever CommandManager suggests it
/// (focus changes, input, or an explicit InvalidateRequerySuggested after a busy state change).
/// </summary>
public sealed class RelayCommand(Func<object?, Task> execute, Predicate<object?>? canExecute = null) : ICommand
{
    public RelayCommand(Action<object?> execute, Predicate<object?>? canExecute = null)
        : this(parameter => { execute(parameter); return Task.CompletedTask; }, canExecute) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

    // Exceptions are handled inside IAdminContext.RunAsync, so async void cannot crash the app here.
    public async void Execute(object? parameter) => await execute(parameter);
}
