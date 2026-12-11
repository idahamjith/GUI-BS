using System.Windows.Input;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>
/// Review moderation. Visitor reviews from the Android app arrive as Pending; an administrator
/// publishes them (they then count toward the public rating) or hides them.
/// </summary>
public sealed class ReviewModerationViewModel : ScreenViewModel
{
    public static IReadOnlyList<string> Filters { get; } = ["Pending", "Published", "Hidden", "All"];

    private readonly IReviewModerationService reviews;
    private IReadOnlyList<ReviewRow> rows = [];
    private ReviewRow? selected;
    private string filter = "Pending";

    public ReviewModerationViewModel(IAdminContext context, IReviewModerationService reviews) : base(context)
    {
        this.reviews = reviews;
        PublishCommand = new RelayCommand(_ => Context.RunAsync(() => SetStatusAsync(ReviewStatus.Published)),
            _ => Idle && IsAdministrator && selected is { Status: not ReviewStatus.Published });
        HideCommand = new RelayCommand(_ => Context.RunAsync(() => SetStatusAsync(ReviewStatus.Hidden)),
            _ => Idle && IsAdministrator && selected is { Status: not ReviewStatus.Hidden });
    }

    public override string Title => "Review moderation";
    public ICommand PublishCommand { get; }
    public ICommand HideCommand { get; }
    public IReadOnlyList<ReviewRow> Rows { get => rows; private set => Set(ref rows, value); }

    public ReviewRow? Selected
    {
        get => selected;
        set { if (Set(ref selected, value)) CommandManager.InvalidateRequerySuggested(); }
    }

    /// <summary>Changing the filter reloads the list.</summary>
    public string Filter
    {
        get => filter;
        set { if (Set(ref filter, value)) Context.RunAsync(LoadAsync); }
    }

    public override async Task LoadAsync()
    {
        ReviewStatus? status = Enum.TryParse<ReviewStatus>(filter, out var parsed) ? parsed : null;
        var keep = selected?.Id;
        Rows = await reviews.ListAsync(Context.Session, status);
        Selected = Rows.FirstOrDefault(row => row.Id == keep);
    }

    private async Task SetStatusAsync(ReviewStatus status)
    {
        var review = selected!;
        await reviews.SetStatusAsync(Context.Session, review.Id, status);
        await LoadAsync();
        Context.Report(status == ReviewStatus.Published
            ? $"Review published. It now shows on {review.ListingTitle} and counts toward its rating."
            : "Review hidden from the public listing.");
    }
}
