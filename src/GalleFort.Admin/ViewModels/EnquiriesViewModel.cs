using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>Read-only list of enquiries sent from the website's contact form, newest first.</summary>
public sealed class EnquiriesViewModel(IAdminContext context, IStaffListingService listings) : ScreenViewModel(context)
{
    private IReadOnlyList<Enquiry> rows = [];
    private Enquiry? selected;

    public override string Title => "Enquiries";
    public IReadOnlyList<Enquiry> Rows { get => rows; private set => Set(ref rows, value); }
    public Enquiry? Selected { get => selected; set => Set(ref selected, value); }

    public override async Task LoadAsync()
    {
        var keep = selected?.Id;
        Rows = await listings.EnquiriesAsync(Context.Session);
        Selected = Rows.FirstOrDefault(row => row.Id == keep) ?? Rows.FirstOrDefault();
    }
}
