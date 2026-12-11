# Galle Fort Tourism

EC3404 GUI Programming group project: a tourist promotion system for Galle Fort, Sri Lanka.
Three linked interfaces share one SQLite database:

| App | Technology | For | Status |
| --- | --- | --- | --- |
| Tourist website (`src/GalleFort.Web`) | HTML5, CSS, JavaScript, React 19, Vite | Visitors | Working |
| Visitor API (`src/GalleFort.Api`) | ASP.NET Core minimal API, .NET 10 | Website and Android app | Working |
| Windows admin app (`src/GalleFort.Admin`) | WPF, XAML, MVVM, .NET 10 | Tourism Board staff | Working |
| Shared library (`src/GalleFort.Shared`) | C#, EF Core 10, SQLite | API and admin app | Working |
| Android app | .NET MAUI, XAML, MVVM | Visitors | Not started: API contract ready, see [docs/android-app.md](docs/android-app.md) |

The website and Android app reach the database **only through the API**. The WPF admin app uses the
shared EF Core library **directly**, as the project brief requires (guideline p.4; Member 3 sheet,
"Data, validation and release"). Both use the same database file and photo folder.

```
src/
  GalleFort.Shared/   models, AppDbContext, migrations, DTOs, staff and visitor services
  GalleFort.Api/      public API, website hosting, demo seed (DemoSetup.cs), seed photo
  GalleFort.Admin/    WPF staff app (Views, ViewModels, Infrastructure, Themes)
  GalleFort.Web/      React website source; `npm run build` writes into GalleFort.Api/wwwroot
tests/
  GalleFort.Tests/    xUnit integration tests for the API and the staff services
docs/                 architecture, API, data model, per-app notes, testing, work log, AI use
```

## Documentation

| Document | Contents |
| --- | --- |
| [docs/architecture.md](docs/architecture.md) | Components, data flow, security controls, design decisions and known deviations |
| [docs/api.md](docs/api.md) | Every endpoint with request and response examples |
| [docs/data-model.md](docs/data-model.md) | ERD, class diagram, constraints, migrations and seed data |
| [docs/admin-app.md](docs/admin-app.md) | WPF screens, MVVM structure, roles and listing workflow |
| [docs/website.md](docs/website.md) | Website pages, components and UI states |
| [docs/android-app.md](docs/android-app.md) | Plan and API contract for the MAUI app (Member 2) |
| [docs/testing.md](docs/testing.md) | Automated tests and the manual acceptance checklist |
| [docs/worklog.md](docs/worklog.md) | What was built, why, and which PDF requirement each part meets |
| [docs/ai-use.md](docs/ai-use.md) | AI-use disclosure required by the brief (p.10) |

## Prerequisites

- Windows 10 or 11 (the admin app is WPF).
- [.NET SDK 10.0.401](https://dotnet.microsoft.com/download) or a later 10.0 feature band (`global.json` pins it).
- [Node.js](https://nodejs.org/) 20.19+ or 22.12+ with npm, to build the website.
- For the Android app (not yet built): the .NET MAUI workload and the Android SDK.

Check with `dotnet --version` and `node --version`.

## 1. Configure the shared data paths

Both apps read the same two environment variables. Each must be an **absolute** path.
If you leave them unset, both apps default to `%LOCALAPPDATA%\GalleFortTourism\gallefort.db` and
`%LOCALAPPDATA%\GalleFortTourism\photos`, which also works on a single demo computer.

| Variable | Meaning |
| --- | --- |
| `GALLEFORT_DB_PATH` | SQLite database file |
| `GALLEFORT_MEDIA_PATH` | Folder holding listing photos (generated `.jpg` names only) |
| `GALLEFORT_WEBSITE_URL` | Admin app only, optional: where the API serves the website, for *View on website* and *QR sign*. Default `http://localhost:5000`; use the computer's network address (for example `http://192.168.1.20:5000`) so printed QR codes work on phones |
| `GALLEFORT_DEMO_ADMIN_PASSWORD` | Setup only: password for `admin@example.test` (15–128 characters) |
| `GALLEFORT_DEMO_EDITOR_PASSWORD` | Setup only: password for `editor@example.test` |
| `GALLEFORT_DEMO_VISITOR_PASSWORD` | Setup only: password for `visitor@example.test` |

Demo passwords are never stored in the repository. An account is created only when its variable is set.

```powershell
$env:GALLEFORT_DB_PATH = "C:\GalleFort\gallefort.db"
$env:GALLEFORT_MEDIA_PATH = "C:\GalleFort\photos"
$env:GALLEFORT_DEMO_ADMIN_PASSWORD = "choose-a-long-admin-passphrase"
$env:GALLEFORT_DEMO_EDITOR_PASSWORD = "choose-a-long-editor-passphrase"
$env:GALLEFORT_DEMO_VISITOR_PASSWORD = "choose-a-long-visitor-passphrase"
```

These lines last only for the current PowerShell window. Set the two path variables in every window
you start an app from, or use **System Properties → Environment Variables** to set them permanently.

## 2. Create the database (one setup command)

```powershell
dotnet run --project src/GalleFort.Api -- --setup
```

This applies the EF Core migrations, then seeds 19 listings (all three categories, every status), demo
accounts, sample reviews in all three moderation states, two sample enquiries and one licensed photo.
It is safe to run again: existing rows are left alone and nothing is duplicated.

## 3. Build the website

```powershell
cd src/GalleFort.Web
npm ci
npm run build      # writes the site into src/GalleFort.Api/wwwroot
cd ../..
```

## 4. Run the API and website

```powershell
dotnet run --project src/GalleFort.Api
```

Open <http://localhost:5000>. The API is under <http://localhost:5000/api>, for example
<http://localhost:5000/api/listings?featured=true>.

To reach it from a phone or the Android emulator, listen on all interfaces and allow the port through
Windows Firewall:

```powershell
dotnet run --project src/GalleFort.Api -- --urls http://0.0.0.0:5000
```

- Android emulator base URL: `http://10.0.2.2:5000`
- Physical phone: `http://<computer's LAN address>:5000`, for example `http://192.168.1.20:5000/places/1`

### QR sign demo

Each published place has a printable sign with a QR code at `/places/{id}/sign`. In the admin app, select
a published listing and press **QR sign**, or open the page directly:

1. Find the computer's network address with `ipconfig` ("IPv4 Address", for example `192.168.1.20`).
2. Start the API on all interfaces (command above) and allow port 5000 through Windows Firewall.
3. Open `http://192.168.1.20:5000/places/1/sign` (the Galle Lighthouse) and press **Print sign**, or show it on screen.
4. Scan it with a phone on the same Wi-Fi: it opens `http://192.168.1.20:5000/places/1`.

If the sign page is opened as `localhost`, it warns that phones cannot use that address and lets you type
the network address instead. See [docs/website.md](docs/website.md#qr-signs).

The API refuses to start if setup has not been run, or if the database was created by a different build.

## 5. Run the admin app

```powershell
dotnet run --project src/GalleFort.Admin
```

Sign in with `admin@example.test` or `editor@example.test` and the passwords you chose in step 1.
The admin app must use the same `GALLEFORT_DB_PATH` and `GALLEFORT_MEDIA_PATH` as the API; if it
cannot find the database it says so and closes.

## Test accounts

| Email | Role | Password | Use |
| --- | --- | --- | --- |
| `admin@example.test` | Administrator | `GALLEFORT_DEMO_ADMIN_PASSWORD` | Admin app: everything |
| `editor@example.test` | Editor | `GALLEFORT_DEMO_EDITOR_PASSWORD` | Admin app: drafts only |
| `visitor@example.test` | Visitor | `GALLEFORT_DEMO_VISITOR_PASSWORD` | API and Android app |
| `reviewer1..3@example.test` | Visitor | random, discarded | Authors of the sample reviews only |

Staff accounts cannot sign in through the public API, and visitor accounts cannot sign in to the admin app.

## Tests

```powershell
dotnet test
```

38 tests: integration tests host the real API in memory against a temporary seeded database. They cover
browsing, visibility rules, filters, open-now in Galle time, registration and login, favourites, reviews,
enquiries, rate limiting, the staff workflow, roles, review moderation, account rules, photo upload and
the admin app's website address setting.
See [docs/testing.md](docs/testing.md).

## Release builds

```powershell
# Windows admin app: a folder you can copy to the demo computer
dotnet publish src/GalleFort.Admin -c Release -o publish/admin

# API with the website (run `npm run build` first)
dotnet publish src/GalleFort.Api -c Release -o publish/api
```

Run `publish/api/GalleFort.Api.exe --setup` once, then `publish/api/GalleFort.Api.exe` and
`publish/admin/GalleFort.Admin.exe`, with the same environment variables as above.

## Database migrations

Migrations live in `src/GalleFort.Shared/Migrations`. After changing a model:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/GalleFort.Shared --startup-project src/GalleFort.Api
```

Then run setup again to apply it. See [docs/data-model.md](docs/data-model.md).

## Troubleshooting

| Problem | Fix |
| --- | --- |
| "Run the API with --setup first" | Run step 2 with the same `GALLEFORT_*` paths the app is using. |
| "The database schema differs from this build" | Pull the latest code and run setup again. |
| "… must be an absolute path" | Use a full path such as `C:\GalleFort\gallefort.db`. |
| Website shows 404 or a blank page | Run `npm run build` in `src/GalleFort.Web`, then restart the API. |
| Admin app cannot sign in | Check the password was set during setup, and that both apps use the same database. |
| "Too many requests" | Rate limits: 5 enquiries per 10 minutes, 10 sign-ins per minute, 10 reviews per 10 minutes. Wait and retry. |
| Phone cannot connect | Start the API with `-- --urls http://0.0.0.0:5000`, use the computer's LAN address, and allow the port in Windows Firewall. |
| Map is blank | The embed needs internet access to openstreetmap.org; the address and map link still work offline. |

## Credits

**Photos**

- *Galle Lighthouse 1* by Philip Nalangan, resized. Source:
  <https://commons.wikimedia.org/wiki/File:Galle_Lighthouse_1.jpg>. Licence:
  [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). File: `src/GalleFort.Api/Fixtures/lighthouse.jpg`.

**Data.** Attraction names and descriptions describe real public landmarks. Every hotel and restaurant,
every person, review, enquiry and email address is invented sample data. Email addresses use the
reserved `example.test` domain. Map tiles come from [OpenStreetMap](https://www.openstreetmap.org/copyright)
contributors (ODbL).

**Libraries.** .NET and ASP.NET Core, Entity Framework Core with SQLite
(Microsoft, MIT), `Microsoft.Extensions.Identity.Core` `PasswordHasher` (MIT), React and React DOM
(MIT), Vite (MIT), [qrcode-generator](https://github.com/kazuhikoarase/qrcode-generator) by Kazuhiko
Arase (MIT; "QR Code" is a registered trademark of DENSO WAVE INCORPORATED), xUnit v3 (Apache 2.0).

**AI use.** AI assistance was used to write parts of this code and documentation. Each use is listed in
[docs/ai-use.md](docs/ai-use.md), as the brief requires (p.10).
#   G U I - B S  
 