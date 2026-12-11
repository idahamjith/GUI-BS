using GalleFort.Admin.Infrastructure;

namespace GalleFort.Admin.ViewModels;

/// <summary>Base for each screen shown in the shell (dashboard, listing managers, reviews, enquiries, staff).</summary>
public abstract class ScreenViewModel(IAdminContext context) : ObservableObject
{
    protected IAdminContext Context { get; } = context;

    public abstract string Title { get; }

    public bool IsAdministrator => Context.IsAdministrator;

    /// <summary>Reloads the screen's data. Called by the shell inside RunAsync, so it may throw.</summary>
    public abstract Task LoadAsync();

    protected bool Idle => !Context.Busy;
}
