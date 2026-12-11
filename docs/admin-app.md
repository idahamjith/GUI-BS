# Windows admin app (WPF)

The Tourism Board's staff app, in `src/GalleFort.Admin`. It is built with WPF, XAML and MVVM and uses
the shared EF Core library directly (Member 3 sheet; brief p.4). Run it with
`dotnet run --project src/GalleFort.Admin` after the setup command (see the [README](../README.md)).

## Screens

| Screen | View / view model | What staff can do |
| --- | --- | --- |
| Sign-in | `LoginView` / `ShellViewModel` | Sign in with a staff email and password. Visitor accounts are refused. |
| Dashboard | `DashboardView` / `DashboardViewModel` | Listing counts by category and by status, reviews waiting for moderation, enquiry count, the 5 latest enquiries, shortcuts to moderation and enquiries |
| Hotels, Attractions, Food | `ListingManagerView` / `ListingManagerViewModel` (one class, created three times with a fixed category) | Filter by name, price range and minimum rating; create, edit, submit, publish, hide, feature, return to draft, delete; manage the photo gallery; open a published listing's public page or its printable QR sign in the browser |
| Review moderation | `ReviewModerationView` / `ReviewModerationViewModel` | Filter by Pending / Published / Hidden / All; read the full review; publish or hide (administrators) |
| Enquiries | `EnquiriesView` / `EnquiriesViewModel` | Read messages sent from the website contact form |
| Staff accounts | `StaffAccountsView` / `StaffAccountsViewModel` | Administrators only: create staff accounts, change roles, disable or enable any account, set a new password |

That is seven views (eight with the three listing managers counted separately), above the brief's
minimum of six (Project Plan, Member 3).

## Structure (MVVM)

```
GalleFort.Admin/
  App.xaml(.cs)              composition root: reads data paths, checks the database, builds the shell
  MainWindow.xaml(.cs)       shell window: header, navigation, notice bar, one ContentControl;
                             DataTemplates map each view model to its view; 30-second idle timer
  Themes/Styles.xaml         shared colours and control styles (same palette as the website)
  Infrastructure/
    ObservableObject.cs      INotifyPropertyChanged base with Set<T>()
    RelayCommand.cs          ICommand with CanExecute, re-queried by WPF's CommandManager
    DialogService.cs         IDialogService: confirmation boxes, the image file picker, opening the browser
    WebsiteAddress.cs        reads GALLEFORT_WEBSITE_URL (where the API serves the website)
    WpfImageSanitizer.cs     IImageSanitizer: decodes, rotates, scales and re-encodes photos with WIC
  ViewModels/
    AdminServices.cs         record of the shared services + IAdminContext (session, busy, RunAsync, Report, Navigate)
    ShellViewModel.cs        sign-in/out, navigation, busy state, notices, error handling, idle sign-out
    ScreenViewModel.cs       base class for screens (Title, LoadAsync)
    DashboardViewModel.cs, ListingManagerViewModel.cs, ListingForm.cs,
    ReviewModerationViewModel.cs, EnquiriesViewModel.cs, StaffAccountsViewModel.cs
  Views/                     one UserControl per screen; code-behind only passes PasswordBox values
```

**Code-behind.** Views contain no logic. The only code-behind passes `PasswordBox.Password` to a command
and clears the box, because WPF does not allow binding that property (doing so would keep the password
in a bindable string).

**Commands and busy state.** Every database call goes through `IAdminContext.RunAsync`. It sets `Busy`, so
every command's `CanExecute` turns false and double clicks cannot submit twice. It also turns failures
into a message in the notice bar:

| Exception | Message shown |
| --- | --- |
| `StaffAccessException` | "Your staff access has changed…", then the app signs out |
| `InvalidOperationException` | The service's own validation or permission message |
| `DbUpdateConcurrencyException` | Someone else changed the record; refresh |
| Anything else | A generic "could not complete" message, so internal details are never shown |

**Editing.** The editor binds to a `ListingForm` (an input model of strings), not to the entity. On
*Save* the form is converted and validated, then `StaffCatalogue.SaveAsync` reloads the record, checks the
`Version` and applies the change in a fresh `DbContext`. The grid and counts reload afterwards. Bindings
use `UpdateSourceTrigger=PropertyChanged`, so pressing **Alt+S** while still typing saves the latest text.

## Roles and permissions

Checked in the shared services on every call (`StaffGuard`), and mirrored in the UI by enabling or
hiding buttons (Member 3 sheet, "Recommended permissions").

| Action | Editor | Administrator |
| --- | :---: | :---: |
| Sign in, dashboard, browse listings, read enquiries and reviews | ✓ | ✓ |
| Create a listing (always starts as Draft) | ✓ | ✓ |
| Edit a listing / its gallery | Drafts only | ✓ |
| Submit a draft for approval | ✓ | ✓ |
| Publish, hide, return to draft, toggle featured | | ✓ |
| Delete a listing (soft delete, after confirmation) | | ✓ |
| View a published listing on the website, open its QR sign | ✓ | ✓ |
| Publish or hide reviews | | ✓ |
| Manage staff accounts | | ✓ |

Account safeguards (`StaffAccounts`):

- There is always at least one enabled administrator, so the last one cannot be demoted or disabled.
- You cannot disable your own account.
- Disabling an account revokes its visitor API sessions straight away.
- A disabled or demoted staff member is signed out on their next action, not just at next sign-in.

The app signs out after **15 minutes** without keyboard or mouse input.

## Listing workflow

```mermaid
stateDiagram-v2
    [*] --> Draft : New listing (editor or admin)
    Draft --> Pending : Submit (editor or admin, must be complete)
    Draft --> Published : Publish (admin, must be complete)
    Pending --> Published : Publish (admin)
    Pending --> Draft : Return to draft (admin)
    Published --> Hidden : Hide (admin, clears featured)
    Hidden --> Published : Publish (admin)
    Hidden --> Draft : Return to draft (admin)
    Published --> Published : Toggle featured (admin)
    Draft --> Deleted : Delete (admin)
    Pending --> Deleted
    Published --> Deleted
    Hidden --> Deleted
    Deleted --> [*]
```

Only **Published** listings appear on the website and in the API. Deleting is a soft delete: the row stays
so its ID is never reused by a different place (a printed QR code keeps pointing at the right listing or
at a "Place unavailable" page).

**Validation.** On every save: title 1–120 characters, non-negative prices with max ≥ min, both coordinates
or neither (within valid ranges), 1–5 hotel stars, opening and closing times in `HH:mm`, a valid contact
email and phone, diet tags from vegetarian / vegan / halal. Before submit or publish, a listing also needs
a description, address and coordinates; attractions need hours and an entry fee (0 for free); food needs
hours and a cuisine. Messages say exactly what to fix, for example "Add a description, address and
coordinates before publication."

## Photos

The gallery sits under the listing editor. Choose a JPEG or PNG and enter alt text and a credit; source and
licence links are optional but must be `https://`.

1. `WpfImageSanitizer` checks the file is a real JPEG/PNG (signature and decoder), at most 5 MiB and
   16 megapixels.
2. It applies the EXIF orientation, scales the long edge to at most 2000 px, and re-encodes as JPEG.
   EXIF, GPS and all other metadata are dropped.
3. `PhotoLibrary` writes the file under a random name in the photo folder and adds the database row
   in the same step. If the database save fails, the file is deleted again.
4. Removing a photo deletes the row and then the file.

A listing holds at most 10 photos. Every gallery change also changes the listing's version, so two staff
editing the same listing cannot overwrite each other.

## Website and QR signs

Under the editor, **View on website** opens the listing's public page and **QR sign** opens its printable
sign (`/places/{id}/sign`, see [website.md](website.md#qr-signs)) in the default browser. Both are
available only for **Published** listings, because the website shows nothing else. Their tooltips say
so even when they are disabled.

The app finds the website at `GALLEFORT_WEBSITE_URL`, or `http://localhost:5000` (the API's default) if
it is not set. For signs that phones can scan, set it to the computer's network address, for example
`http://192.168.1.20:5000`. Only the scheme, host and port are kept. An address that is not `http` or
`https`, or that contains a user name or password, stops the app at startup with a message, like the
database path checks. If no browser opens, the notice bar shows the address to open by hand.

## Keyboard access

Every control can be reached with Tab, and labels are linked to their inputs (`Label.Target`). Access keys:

| Keys | Action |
| --- | --- |
| Alt+D / H / A / F / V / E / C | Dashboard, Hotels, Attractions, Food, Reviews, Enquiries, Staff accounts |
| Alt+R | Refresh |
| Alt+O | Sign out |
| Alt+N | New listing |
| Alt+S | Save listing (on the sign-in screen: Sign in) |
| Alt+M | Find by name |
| Alt+U | Choose and upload a photo |
| Alt+W | View the selected listing on the website (on the Reviews screen, Alt+W moves to the *Show* filter instead) |
| Alt+Q | Open the selected listing's QR sign |
| Enter in a filter box | Search |

## Release build

```powershell
dotnet publish src/GalleFort.Admin -c Release -o publish/admin
```

Copy `publish/admin` to the demo computer and run `GalleFort.Admin.exe` with the same `GALLEFORT_DB_PATH`
and `GALLEFORT_MEDIA_PATH` as the API, and `GALLEFORT_WEBSITE_URL` set to the API's network address. If the database is missing or from another build, the app shows
"Run the API with --setup first…" and closes.
