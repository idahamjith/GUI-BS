using System.Globalization;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GalleFort.Admin.Infrastructure;
using GalleFort.Shared;

namespace GalleFort.Admin.ViewModels;

/// <summary>A gallery photo with a small preview loaded from the shared photo directory.</summary>
public sealed record PhotoItem(PhotoRow Row, ImageSource? Thumbnail);

/// <summary>
/// One listing manager per category (hotels, attractions, food), sharing this class and one view.
/// Left: filtered grid. Right: editor bound to <see cref="ListingForm"/>, workflow buttons and the gallery.
/// </summary>
public sealed class ListingManagerViewModel : ScreenViewModel
{
    public static IReadOnlyList<string> RatingOptions { get; } = ["Any", "1+", "2+", "3+", "4+", "5"];

    private readonly AdminServices services;
    private IReadOnlyList<StaffListingRow> rows = [];
    private StaffListingRow? selected;
    private ListingForm form;
    private IReadOnlyList<PhotoItem> photos = [];
    private PhotoItem? selectedPhoto;
    private int photoRequest;

    public ListingManagerViewModel(IAdminContext context, AdminServices services, ListingCategory category) : base(context)
    {
        this.services = services;
        Category = category;
        form = new ListingForm(new Listing { Category = category });

        SearchCommand = new RelayCommand(_ => Context.RunAsync(LoadAsync), _ => Idle);
        ClearFiltersCommand = new RelayCommand(_ => Context.RunAsync(ClearFiltersAsync), _ => Idle);
        NewCommand = new RelayCommand(_ => Selected = null, _ => Idle);
        SaveCommand = new RelayCommand(_ => Context.RunAsync(SaveAsync), _ => Idle && CanEditSelected);
        ActionCommand = new RelayCommand(parameter => Context.RunAsync(() => ApplyAsync(ParseAction(parameter))),
            parameter => Idle && selected is not null && Available(ParseAction(parameter)));
        AddPhotoCommand = new RelayCommand(_ => Context.RunAsync(AddPhotoAsync), _ => Idle && selected is not null && CanEditSelected);
        RemovePhotoCommand = new RelayCommand(_ => Context.RunAsync(RemovePhotoAsync),
            _ => Idle && selected is not null && selectedPhoto is not null && CanEditSelected);
        ViewOnWebsiteCommand = new RelayCommand(_ => OpenWebsitePage(""), _ => Idle && IsPublic);
        QrSignCommand = new RelayCommand(_ => OpenWebsitePage("/sign"), _ => Idle && IsPublic);
    }

    public ListingCategory Category { get; }
    public override string Title => Category switch
    {
        ListingCategory.Hotel => "Hotels and stays",
        ListingCategory.Attraction => "Attractions",
        _ => "Food and drink"
    };
    public bool IsHotel => Category == ListingCategory.Hotel;
    public bool IsAttraction => Category == ListingCategory.Attraction;
    public bool IsFood => Category == ListingCategory.Food;

    public ICommand SearchCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand NewCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ActionCommand { get; }
    public ICommand AddPhotoCommand { get; }
    public ICommand RemovePhotoCommand { get; }
    public ICommand ViewOnWebsiteCommand { get; }
    public ICommand QrSignCommand { get; }

    /// <summary>The website shows published listings only; any other status opens "Place unavailable".</summary>
    private bool IsPublic => selected?.Listing.Status == ListingStatus.Published;

    // Filters (bound to the filter bar)
    public string Search { get; set; } = "";
    public string MinPrice { get; set; } = "";
    public string MaxPrice { get; set; } = "";
    public string MinRating { get; set; } = "Any";

    public IReadOnlyList<StaffListingRow> Rows { get => rows; private set => Set(ref rows, value); }

    public StaffListingRow? Selected
    {
        get => selected;
        set
        {
            if (!Set(ref selected, value))
                return;
            Form = new ListingForm(value?.Listing ?? new Listing { Category = Category });
            Notify(nameof(EditTitle));
            Notify(nameof(PermissionHint));
            Notify(nameof(HasSelection));
            CommandManager.InvalidateRequerySuggested();
            _ = LoadPhotosAsync();
        }
    }

    public bool HasSelection => selected is not null;
    public ListingForm Form { get => form; private set => Set(ref form, value); }
    public string EditTitle => selected is null ? "New listing" : $"Listing {selected.Listing.Id} · {selected.Listing.Status}";

    /// <summary>Explains why buttons are unavailable, instead of leaving staff to guess.</summary>
    public string PermissionHint =>
        IsAdministrator ? "" :
        selected is null || selected.Listing.Status == ListingStatus.Draft
            ? "Editors save drafts and submit them for approval. An administrator publishes, hides and features listings."
            : "Editors can change drafts only. Ask an administrator to return this listing to draft.";

    // Gallery
    public IReadOnlyList<PhotoItem> Photos { get => photos; private set => Set(ref photos, value); }

    public PhotoItem? SelectedPhoto
    {
        get => selectedPhoto;
        set { if (Set(ref selectedPhoto, value)) CommandManager.InvalidateRequerySuggested(); }
    }

    public string PhotoAltText { get; set; } = "";
    public string PhotoCredit { get; set; } = "";
    public string PhotoSourceUrl { get; set; } = "";
    public string PhotoLicenseUrl { get; set; } = "";

    private bool CanEditSelected => selected is null || IsAdministrator || selected.Listing.Status == ListingStatus.Draft;

    public override Task LoadAsync() => ReloadAsync(selected?.Listing.Id);

    private async Task ReloadAsync(int? selectId)
    {
        var filter = new StaffListingFilter(Category, Search, WholeNumber(MinPrice, "minimum price"),
            WholeNumber(MaxPrice, "maximum price"), RatingFilter());
        Rows = await services.Listings.BrowseAsync(Context.Session, filter);
        Selected = Rows.FirstOrDefault(row => row.Listing.Id == selectId);
    }

    private async Task ClearFiltersAsync()
    {
        Search = MinPrice = MaxPrice = "";
        MinRating = "Any";
        Notify(nameof(Search));
        Notify(nameof(MinPrice));
        Notify(nameof(MaxPrice));
        Notify(nameof(MinRating));
        await LoadAsync();
    }

    private async Task SaveAsync()
    {
        var saved = await services.Listings.SaveAsync(Context.Session, Form.Read());
        await ReloadAsync(saved.Id);
        if (Selected is null)
            await ClearFiltersAsync(); // the saved listing is hidden by the current filters
        Selected ??= Rows.FirstOrDefault(row => row.Listing.Id == saved.Id);
        Context.Report("Listing saved.");
    }

    private async Task ApplyAsync(ListingAction action)
    {
        var listing = selected!.Listing;
        if (action == ListingAction.Delete && !services.Dialogs.Confirm("Delete listing",
                $"Delete \"{listing.Title}\"? It disappears from the website and the app. This cannot be undone here."))
            return;

        await services.Listings.ApplyAsync(Context.Session, listing.Id, listing.Version, action);
        await ReloadAsync(action == ListingAction.Delete ? null : listing.Id);
        Context.Report(action switch
        {
            ListingAction.Submit => "Listing submitted for approval.",
            ListingAction.Publish => "Listing published. It is visible on the website and in the app.",
            ListingAction.Hide => "Listing hidden from the website and the app.",
            ListingAction.ReturnToDraft => "Listing returned to draft so an editor can change it.",
            ListingAction.Delete => "Listing deleted.",
            _ => "Featured status updated."
        });
    }

    private bool Available(ListingAction action)
    {
        var status = selected!.Listing.Status;
        return action switch
        {
            ListingAction.Submit => status == ListingStatus.Draft,
            ListingAction.Publish => IsAdministrator && status != ListingStatus.Published,
            ListingAction.Hide or ListingAction.ToggleFeatured => IsAdministrator && status == ListingStatus.Published,
            ListingAction.ReturnToDraft => IsAdministrator && status is ListingStatus.Pending or ListingStatus.Hidden,
            ListingAction.Delete => IsAdministrator,
            _ => false
        };
    }

    private async Task AddPhotoAsync()
    {
        // Ask for the text first, so staff never pick a file and then lose it to a validation error.
        if (string.IsNullOrWhiteSpace(PhotoAltText) || string.IsNullOrWhiteSpace(PhotoCredit))
            throw new InvalidOperationException("Enter the photo's alt text and credit first, then choose the file.");
        if (services.Dialogs.ChooseImageFile() is not { } path)
            return;
        if (new FileInfo(path).Length > PhotoLibrary.MaxUploadBytes)
            throw new InvalidOperationException("Choose a JPEG or PNG file of up to 5 MB.");

        var listing = selected!.Listing;
        var content = await File.ReadAllBytesAsync(path);
        await services.Photos.AddAsync(Context.Session, listing.Id, listing.Version,
            new PhotoUpload(content, PhotoAltText, PhotoCredit, PhotoSourceUrl, PhotoLicenseUrl));

        PhotoAltText = PhotoCredit = PhotoSourceUrl = PhotoLicenseUrl = "";
        Notify(nameof(PhotoAltText));
        Notify(nameof(PhotoCredit));
        Notify(nameof(PhotoSourceUrl));
        Notify(nameof(PhotoLicenseUrl));
        await ReloadAsync(listing.Id);
        Context.Report(listing.Status == ListingStatus.Published
            ? "Photo added. It is now in the public gallery."
            : "Photo added. It will appear publicly once the listing is published.");
    }

    private async Task RemovePhotoAsync()
    {
        var photo = selectedPhoto!.Row;
        if (!services.Dialogs.Confirm("Remove photo", $"Remove the photo \"{photo.AltText}\" from this listing?"))
            return;
        var listing = selected!.Listing;
        await services.Photos.RemoveAsync(Context.Session, photo.Id, listing.Version);
        await ReloadAsync(listing.Id);
        Context.Report("Photo removed.");
    }

    /// <summary>Opens the listing's public page, or its printable QR sign, in the default browser.</summary>
    private void OpenWebsitePage(string page)
    {
        var address = new Uri(services.Website, $"places/{selected!.Listing.Id}{page}");
        try
        {
            services.Dialogs.OpenInBrowser(address);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Context.Report($"No web browser could be opened. Open {address} in a browser yourself.");
        }
    }

    /// <summary>Loads the gallery of the selected listing. Ignores results that arrive after the selection changed.</summary>
    private async Task LoadPhotosAsync()
    {
        var request = ++photoRequest;
        var listingId = selected?.Listing.Id;
        SelectedPhoto = null;
        if (listingId is null)
        {
            Photos = [];
            return;
        }
        try
        {
            var found = await services.Photos.ListAsync(Context.Session, listingId.Value);
            if (request == photoRequest)
                Photos = found.Select(row => new PhotoItem(row, Thumbnail(services.Photos.PathOf(row)))).ToList();
        }
        catch (Exception)
        {
            if (request == photoRequest)
            {
                Photos = [];
                Context.Report("The photos for this listing could not be loaded. Refresh to try again.");
            }
        }
    }

    private static ImageSource? Thumbnail(string path)
    {
        if (!File.Exists(path))
            return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad; // read fully now, so the file is not locked
            image.DecodePixelWidth = 240;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is IOException or NotSupportedException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static ListingAction ParseAction(object? parameter) =>
        Enum.TryParse<ListingAction>(parameter as string, out var action) ? action : (ListingAction)(-1);

    private double? RatingFilter() => MinRating is { Length: > 0 } text && char.IsAsciiDigit(text[0]) ? text[0] - '0' : null;

    private static int? WholeNumber(string text, string name)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= 0)
            return value;
        throw new InvalidOperationException($"Enter a whole number of 0 or more for the {name} filter.");
    }
}
