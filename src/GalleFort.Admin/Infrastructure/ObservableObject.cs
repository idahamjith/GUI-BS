using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GalleFort.Admin.Infrastructure;

/// <summary>Base class for view models: raises PropertyChanged so XAML bindings update.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Sets a backing field and notifies when the value changed. Returns true if it changed.</summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Notify(name);
        return true;
    }
}
