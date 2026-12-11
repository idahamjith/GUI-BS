# Architecture

This document describes how the Galle Fort Tourism system is put together and why. It follows the
*Technical Architecture and Security Report* (referred to below as "the report", with its section
numbers) and the EC3404 project guideline ("the brief").

## Components

```mermaid
flowchart LR
    subgraph Visitors
        Browser["Tourist website<br/>React 19 (src/GalleFort.Web)"]
        Phone["Android app<br/>.NET MAUI (planned)"]
    end
    subgraph Host["Demo computer"]
        Api["Visitor API + static website<br/>ASP.NET Core (src/GalleFort.Api)"]
        Admin["Admin app<br/>WPF MVVM (src/GalleFort.Admin)"]
        Shared["Shared library<br/>EF Core models, services, migrations<br/>(src/GalleFort.Shared)"]
        Db[("SQLite<br/>GALLEFORT_DB_PATH")]
        Media[["Photo folder<br/>GALLEFORT_MEDIA_PATH"]]
    end
    Browser -- "HTTP JSON /api/*" --> Api
    Phone -- "HTTP JSON + Bearer token" --> Api
    Api --> Shared
    Admin --> Shared
    Shared --> Db
    Shared --> Media
    Api -- "GET /api/photos/{id}" --> Media
```

| Component | Responsibility | Talks to |
| --- | --- | --- |
| `GalleFort.Shared` | Entity models, `AppDbContext`, migrations, DTOs, and every business rule: listing workflow, roles, moderation, accounts, photos, visitor sessions | SQLite, photo folder |
| `GalleFort.Api` | Public JSON API, hosts the built website, rate limits, security headers, bearer-token authentication, demo seed (`--setup`) | Shared library |
| `GalleFort.Admin` | Staff desktop app: dashboard, listing managers, moderation, enquiries, staff accounts | Shared library **directly** (brief p.4) |
| `GalleFort.Web` | Public website; built by Vite into `GalleFort.Api/wwwroot` and served from the same origin as the API | API over HTTP |
| Android app | Visitor app (not built yet, see [android-app.md](android-app.md)) | API over HTTP |

### Why business rules live in the shared library

The admin app does not go through the API: the brief requires WPF to use EF Core directly. So the
permission checks cannot sit in API endpoints. Every rule (who may publish, what an editor may change,
the last-administrator guard, photo validation) is in a service class in `GalleFort.Shared`, and both the
API and the WPF view models call those services. The UI only hides buttons as a convenience; the service
check is what is enforced (Member 3 sheet: "Check permissions inside the service methods as well as the UI").

| Service (Shared) | Interface | Used by |
| --- | --- | --- |
| `ListingQueries` | `IListingQueryService` | API: browse, detail, photo lookup |
| `VisitorAccounts` | `IVisitorAccountService` | API: register, login, token validation, logout |
| `VisitorActions` | `IVisitorActionService` | API: favourites, review submission |
| `StaffCatalogue` | `IStaffListingService` | Admin: sign-in, counts, browse, save, workflow actions |
| `ReviewModeration` | `IReviewModerationService` | Admin: review queue, publish/hide |
| `StaffAccounts` | `IStaffAccountService` | Admin: create, role, disable, reset password |
| `PhotoLibrary` | `IPhotoLibrary` | Admin: add/remove photos (image re-encoding via `IImageSanitizer`) |

## One database, two writers

Both host processes open the same SQLite file. `DataStore` (Shared) resolves the paths from
`GALLEFORT_DB_PATH` and `GALLEFORT_MEDIA_PATH`, insists they are absolute, and creates a **short-lived
`AppDbContext` per operation** (Member 3 sheet: "short-lived DbContext per command or query").

- `DataStore.VerifyAsync` runs when either app starts. It refuses to run if setup has not been done, or if
  the database's applied migrations differ from the build's migrations, so the two apps can never run
  against mismatched schemas.
- Concurrent edits are caught with an optimistic concurrency token: every listing has a `Version` GUID
  that changes on each save, workflow action or gallery change. A staff action carries the version it
  loaded; if someone else changed the listing in between, the action fails with "This listing changed. Refresh the list
  and reapply your edits." (report §9).
- Multi-step changes (account disabling plus session revocation, photo file plus database row) run in a
  transaction. Photo files are staged, then moved into place before the commit and deleted again if the
  commit fails, so the folder and the database stay consistent.

## Request flow examples

**A visitor opens a listing on the website**

1. The browser requests `/places/5`; the API returns `index.html` (SPA fallback route).
2. React calls `GET /api/listings/5`.
3. `ListingQueries.DetailAsync` loads the listing only if it is `Published` and not deleted, with its photos
   and **published** reviews only, and projects it into a `ListingDetail` DTO.
4. Photos are fetched as `GET /api/photos/{id}`; the API looks up the generated file name in the
   database (never from the URL) and serves it only while the parent listing is published.

**An editor adds an attraction and an administrator publishes it**

1. Editor saves a new listing in the Attractions manager → `StaffCatalogue.SaveAsync` validates and stores
   it as `Draft`, writing an audit event.
2. Editor clicks *Submit for approval* → `ApplyAsync(Submit)` checks the publication requirements
   (description, address, coordinates, hours, fee) and moves it to `Pending`.
3. Administrator clicks *Publish* → `Published`. The next website or app request shows it.

## Security controls

| Control | Where | Report |
| --- | --- | --- |
| Passwords hashed with ASP.NET Core Identity `PasswordHasher` (salted PBKDF2, versioned, rehash on upgrade) | `AccountRules.Passwords` | §6 |
| Password length 15–128, no composition rules | `AccountRules.Passwords` | §6 |
| Unknown emails are checked against a dummy hash, and every failure returns the same message, so responses do not reveal which accounts exist | `AccountRules`, `VisitorEndpoints` | §6 |
| Visitor bearer tokens: 32 random bytes, sent Base64Url, stored only as a SHA-256 digest, 45-minute lifetime, revoked on logout and when the account is disabled | `VisitorAccounts`, `VisitorTokenHandler` | §6 |
| Staff cannot use the public API; visitors cannot use the admin app | `VisitorAccounts.SignInAsync`, `StaffCatalogue.SignInAsync` | §6 |
| Staff role re-checked from the database on **every** action, so a disabled or demoted account loses access immediately | `StaffGuard.RequireStaffAsync` | §6 |
| Admin app signs out after 15 idle minutes | `ShellViewModel.CheckIdle` | §6 |
| Rate limits: enquiries 5/10 min per IP, sign-in and registration 10/min per IP, reviews 10/10 min per visitor; 429 with `Retry-After` | `Program.cs` | §10 |
| Request bodies limited to 16 KiB | `Program.cs` | §10 |
| Security headers: CSP, `nosniff`, `Referrer-Policy`, `frame-ancestors 'none'`; `Cache-Control: no-store` on API responses | `Program.cs` | §10 |
| Consistent `application/problem+json` errors with field errors for 400 | `Program.cs`, endpoints | §7 |
| Uploaded images: JPEG/PNG signature check, 5 MiB and 16 MP limits, decoded and re-encoded as JPEG (EXIF orientation applied, all metadata stripped, long edge ≤ 2000 px), random file names | `PhotoLibrary`, `WpfImageSanitizer` | §11 |
| Photo credits and https-only source/licence links required | `PhotoLibrary` | §11 |
| Reviews start `Pending`; only published reviews are public or counted in ratings; reviewers are shown by display name, never email | `VisitorActions`, `ListingQueries` | §11 |
| Audit log of every privileged staff change (who, what, which record, when; never the content) | `StaffGuard.Audit` | §9 |
| Database check constraints for prices, coordinates, featured flag, statuses, roles and ratings | `AppDbContext` | §8–9 |
| Soft delete for listings, so IDs printed on QR signs are never reused | `StaffCatalogue` | §9, §11 |
| No secrets in the repository: demo passwords come from environment variables | `DemoSetup` | §13 |

## Known deviations and limitations

These are deliberate simplifications or open items. Each should be discussed in the report's
"limitations" section.

| Item | What the code does | Why / next step |
| --- | --- | --- |
| Listing inheritance | One `Listing` table with nullable category-specific columns, not a class hierarchy | Simpler queries and one editor form; the category decides which fields are required |
| Registration response | `POST /api/auth/register` returns a token immediately (201), so the app need not log in again | Matches the mobile flow |
| Duplicate email | Registration returns 409 "An account with this email already exists" | Reveals that an email is registered. Acceptable for a demo; the stricter option is a generic response plus email confirmation |
| Password blocklist | Not implemented; only the 15-character minimum | Add a breached-password list if time allows (report §6) |
| Per-account lockout | Only per-IP rate limiting | Add per-account backoff for staff sign-in |
| Staff sign-in rate limit | The admin app is local, so API rate limits do not apply to it | Acceptable on a single demo computer |
| Photo metadata | The `Photo` table has no content-type or size columns; every stored file is a re-encoded JPEG | Size is limited before decoding |
| SQLite WAL mode | Not enabled; default journal with a 5-second busy timeout | Enable WAL if the two apps contend under load |
| HTTPS | The API listens on plain HTTP by default | For the phone demo on a private network. Use HTTPS with a trusted certificate for any real deployment (report §12) |
| CORS | None: the website is served from the API's own origin | Add an explicit allowed origin only if the site is ever hosted separately |
| QR codes | Generated in the browser on the sign page `/places/{id}/sign`; the admin app opens it with *QR sign* | The code holds the address the page was opened from, so open it (or set `GALLEFORT_WEBSITE_URL`) with the computer's network address, not `localhost`. See [website.md](website.md#qr-signs) |
| Android app | Not built | API contract ready; see [android-app.md](android-app.md) |
