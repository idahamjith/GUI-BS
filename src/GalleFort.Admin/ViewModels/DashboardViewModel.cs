using System.Windows.Input;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>Dashboard: listing counts by category and status, pending reviews and the latest enquiries.</summary>
public sealed class DashboardViewModel : ScreenViewModel
{
    private readonly IStaffListingService listings;
    private CatalogueCounts? counts;
    private IReadOnlyList<Enquiry> recentEnquiries = [];

    public DashboardViewModel(IAdminContext context, IStaffListingService listings) : base(context)
    {
        this.listings = listings;
        OpenCommand = new RelayCommand(parameter => Context.Navigate((string)parameter!), _ => Idle);
    }

    public override string Title => "Dashboard";
    public ICommand OpenCommand { get; }
    public CatalogueCounts? Counts { get => counts; private set => Set(ref counts, value); }
    public IReadOnlyList<Enquiry> RecentEnquiries { get => recentEnquiries; private set => Set(ref recentEnquiries, value); }

    public override async Task LoadAsync()
    {
        Counts = await listings.CountsAsync(Context.Session);
        RecentEnquiries = await listings.EnquiriesAsync(Context.Session, take: 5);
    }
}
