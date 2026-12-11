# Android tourist app (.NET MAUI): plan and contract

**Status: not started.** The server side it needs is finished and tested: browse, detail, photos,
registration, login, logout, favourites and review submission (see [api.md](api.md)). This page is the
hand-off for Member 2. It follows the Member 2 sheet and the Project Plan.

Building it needs the .NET MAUI workload and the Android SDK, which are several gigabytes:

```powershell
dotnet workload install maui-android
# Android SDK + an emulator image: easiest through Visual Studio's "Mobile development with .NET" workload,
# or Android Studio's SDK Manager.
```

## Suggested project

```
src/GalleFort.Mobile/          (dotnet new maui -n GalleFort.Mobile, Android target only)
  MauiProgram.cs               DI registration: HttpClient, services, view models, pages
  AppShell.xaml                routes: splash, login, register, home, list/{category}, place/{id}, favourites, nearby
  Services/
    ApiClient.cs               one configured HttpClient; base URL from settings; problem-details → exceptions
    SessionService.cs          token in SecureStorage, expiry check, sign-out clears it
    LocationService.cs         foreground location on demand; fallback to Galle Fort centre
  ViewModels/                  HomeViewModel, ListingListViewModel(category), ListingDetailViewModel,
                               FavouritesViewModel, LoginViewModel, RegisterViewModel, NearbyViewModel
  Views/                       one ContentPage per screen, CollectionView for lists
```

Reuse the DTO records from `GalleFort.Shared/CatalogueContracts.cs` and `VisitorAccounts.cs`
(`ListingSummary`, `ListingDetail`, `PhotoView`, `ReviewView`, `PageResult<T>`, `VisitorToken`). Either
reference the shared project, or copy only those records, since the mobile app must not include EF Core.

## Screens (minimum eight)

| Screen | API calls | Notes |
| --- | --- | --- |
| Splash | – | Check for a stored, unexpired token |
| Login / Register | `POST /auth/login`, `POST /auth/register` | Show field errors from `errors.email` / `errors.password`; 409 → "already registered, sign in"; allow "Browse as guest" |
| Home | `GET /listings?featured=true` | Featured cards, three category entries, "Near me" |
| Hotels / Attractions / Food lists | `GET /listings?category=…&q=&minPrice=&maxPrice=&minRating=` (+ `diet`, `openNow` for food) | One `ListingListViewModel` parameterised by category |
| Detail | `GET /listings/{id}` | Gallery (resolve `photo.url` against the base URL), credits, fields for the category, map/location, Call (`PhoneDialer`) and Email (`Email.ComposeAsync`), Save, Write review |
| Favourites | `GET /favourites`, `PUT`/`DELETE /favourites/{id}` | Sign-in required; reload after every change |
| Nearby | `GET /listings?pageSize=50` for each category, then sort by distance on the phone | Use `Location.CalculateDistance`; if permission is denied, say so and use the Galle Fort centre (6.0270, 80.2170) |
| Write review | `POST /listings/{id}/reviews` | On 201 say "Thanks: your review will appear after moderation". Handle 409 (already reviewed) and 400 |

## Rules from the API

- Send `Authorization: Bearer <accessToken>` on favourites, reviews and logout.
- A **401** from any protected call means the token expired (45 minutes) or was revoked: clear it and
  show the login screen. There is no refresh token.
- **404** on a detail page means the listing is no longer public: show "This place is unavailable" and
  remove it from local lists.
- **429** means too many attempts: show the `title` and wait.
- Photo URLs are relative (`/api/photos/7`); combine them with the base URL.
- Opening hours are minutes after midnight in Galle time (UTC+05:30).

## Base URL per environment

| Where | Base URL |
| --- | --- |
| Android emulator | `http://10.0.2.2:5000` |
| Phone on the demo Wi-Fi | `http://<demo computer's LAN IP>:5000` |

Start the API with `dotnet run --project src/GalleFort.Api -- --urls http://0.0.0.0:5000` and allow
port 5000 through Windows Firewall. The API uses plain HTTP on the private demo network, so allow
cleartext traffic **only in the Debug build**, for example with a debug-only
`network_security_config.xml` limited to those hosts. Keep it out of the release APK (Member 2 sheet,
"Local connectivity").

## Acceptance checks (Member 2 sheet, M3)

- [ ] Sign in, close and reopen the app: still signed in until the token expires.
- [ ] Save a favourite, reopen: it is still there; remove it: it is gone.
- [ ] Submit a review: "pending" message; it appears after an administrator publishes it in the admin app.
- [ ] Deny location: the nearby list still works around Galle Fort, with a label saying so.
- [ ] Turn the network off: a retry state, no crash; turn it on and retry.
- [ ] Hide a listing in the admin app: it disappears from lists after refresh, and its detail shows unavailable.
- [ ] Touch targets at least 44 × 44; icon-only buttons have `SemanticProperties.Description`.
- [ ] Usability test with at least three people outside the group; record the problems and changes.
- [ ] Publish an installable APK (`dotnet publish -f net10.0-android -c Release`) and install that exact file on a phone.
