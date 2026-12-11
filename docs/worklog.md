# Work log and requirement traceability

What was built in this round of work, why, and which PDF requirement each part meets.

PDF sources (repository root, not committed):

| Short name | File |
| --- | --- |
| Brief | `End Semester Project_261112_092333.pdf` (EC3404 project guideline) |
| Plan | `Galle Fort Tourism - Project Plan.pdf` |
| M1–M4 | `Galle Fort - Member 1…4 - ….pdf` (per-member task sheets) |
| Report | `Galle Fort Tourism - Technical Architecture and Security Report.pdf` (§ = its section numbers) |

## 1. Fixes to the existing code

| Problem | Cause | Fix |
| --- | --- | --- |
| Characters such as `–`, `…`, `·`, `★`, `→`, `é` showed as `?` on the website and in the admin app | The files had been saved in a non-UTF-8 encoding, which replaced every non-ASCII character with a real `?` byte (0x3F) | Restored every character in `app.jsx`, `MainWindow.xaml` and the admin view model; added `.editorconfig` with `charset = utf-8` so editors keep UTF-8. One leftover (`address ? map link`) was found later from a screenshot and fixed |
| Pressing **Alt+S** while typing saved the old value of the field being typed in | WPF `TextBox` bindings update on focus loss by default, and an access key does not move focus | All editor bindings use `UpdateSourceTrigger=PropertyChanged` |

**Correction to the earlier code scan.** It reported "the admin app bypasses the API" as a defect. That
was wrong: the brief (p.4), the Plan ("WPF accesses the same database through EF Core") and M3 ("WPF uses
the shared EF Core library directly") all require it. The rules are kept consistent by putting them in the
shared library instead (see [architecture.md](architecture.md)).

## 2. Shared library (`src/GalleFort.Shared`): Member 4

| Added | Purpose | Requirement |
| --- | --- | --- |
| `User.DisplayName` | Public alias shown with reviews instead of the email | Report §11 (privacy) |
| `Favourite` (composite key) | One favourite per user and listing | M4 "Enforce one favourite per user and listing" |
| `VisitorSession` | Hashed, expiring, revocable bearer tokens | M4 "issue expiring API bearer tokens"; Report §6 |
| `AuditEvent.TargetType/TargetId` | Audit reviews, photos and accounts, not just listings | Report §9 |
| Check constraints for review status and user role | Database-level safety net | Report §8–9 |
| `AccountRules` (`Passwords`, `Emails`) | One shared password hasher/verifier and email normaliser for both apps | M4 "vetted password hashing library with a shared verifier"; M3 "Keep … password verification in the shared service" |
| `StaffGuard` | Re-checks the staff member's role from the database on every action; editor-may-only-change-drafts rule; audit helper | M3 "Check permissions inside the service methods as well as the UI" |
| `StaffCatalogue` (rewritten) | Sign-in, dashboard counts, filtered browse, save, workflow actions (Submit, Publish, Hide, ToggleFeatured, ReturnToDraft, Delete) | M3 "Suggested commands"; Plan, Member 3 |
| `ReviewModeration` | Moderation queue; publish/hide (administrators) | M3 "Moderation and staff" |
| `StaffAccounts` | Create staff, change role, disable/enable, reset password; last-admin and self-disable guards | M3 "administrator-only staff creation and role management" |
| `PhotoLibrary` | Validated photo upload/removal with generated names; file and row kept consistent | M3 "Gallery and deletion"; M4 "shared photo service that validates and generates filenames" |
| `VisitorAccounts`, `VisitorActions` | Registration (Visitor role only), login, token validation, logout, favourites, reviews (start Pending) | M4 "Registration and session", "Visitor actions" |
| `ListingRules.DietTags` | One list of allowed diet tags for the API filter and the editor | M1/M4 diet filter |
| UTC `DateTime` convention | SQLite loses the time zone; times now read back as UTC and are sent with `Z` | M4 JSON conventions |
| Migration `VisitorAccountsAndModeration` | Schema for all of the above, plus a data update for existing audit rows | M4 "code-first migrations" |

## 3. API (`src/GalleFort.Api`): Member 4

| Added | Requirement |
| --- | --- |
| `VisitorEndpoints`: `/auth/register`, `/auth/login`, `/auth/logout`, `/favourites` (GET, PUT, DELETE), `/listings/{id}/reviews` | M4 "API contract and handoff" |
| `VisitorTokenHandler`: bearer authentication against hashed sessions; 401 problem response | M4 "Authorise protected actions from the token identity"; "Use 401 for missing or expired authentication" |
| Rate limits for sign-in/registration and reviews (enquiries already had one); 429 with `Retry-After` | Report §10 |
| Endpoints split into `CatalogueEndpoints` and `VisitorEndpoints`; enquiries use the injectable clock | Testability |
| `DemoSetup` rewritten: 19 listings covering every category, status and filter (overlapping prices, ratings, diet tags, overnight hours), demo staff and visitor accounts from environment variables, sample reviewers, reviews in every moderation state, sample enquiries, a credited photo; repeatable | M4 "repeatable seed task with all categories, licensed photos, several filter combinations and demo staff roles"; Plan "Seed hotels, attractions and restaurants…" |
| A published build serves its website from its own folder, wherever it is started from | M3/M4 final hand-off on the demo computer |
| `public partial class Program` | Lets the tests host the API |

## 4. Admin app (`src/GalleFort.Admin`): Member 3

Restructured from one large window and view model into an MVVM shell with one view model and one view per
screen (details in [admin-app.md](admin-app.md)).

| Screen / feature | Requirement |
| --- | --- |
| Sign-in bound to a command; role loaded from the shared service | M3 "Login and dashboard" |
| Dashboard: counts by category and status, pending reviews, recent enquiries | M3 "Login and dashboard" |
| Hotels, Attractions, Food managers (one shared view model): DataGrid, name/price/rating filters, editor, Save/Submit/Publish/Hide/ToggleFeatured/Delete commands, delete confirmation | M3 "Listing managers", "Suggested commands" |
| Photo gallery: upload with alt text and credit, removal with confirmation, WIC re-encoding | M3 "Gallery and deletion"; Report §11 |
| Review moderation view | M3 "Moderation and staff" |
| Enquiries view | M3 "Provide an enquiries view" |
| Staff accounts view (administrators only) | M3 "administrator-only staff creation and role management view" |
| Busy state disables commands; errors shown in a notice bar | M3 "Bind command availability to the selected record, role and busy state" |
| 15-minute idle sign-out | Report §6 |
| Database check at startup | M3 "Run that build with the documented database and photo paths" |

Bugs found by running the app and fixed: a duplicate resource key (`Danger`) that crashed startup, a
`TextBlock` style set twice, and a local `Visibility` value that overrode a style trigger.

## 5. Website (`src/GalleFort.Web`): Member 1

| Change | Requirement |
| --- | --- |
| Restored the lost characters (see §1) | – |
| Reviews show the reviewer's display name | M2/M4 "Display published reviews" |
| The error notice lists per-field messages from a 400 response | M1 "map 400 validation errors back to their fields" |

## 6. Tests and documentation

- `tests/GalleFort.Tests`: 28 integration tests, all passing ([testing.md](testing.md)). Now 38 after §7.
- `README.md`: build-and-run steps for each app, setup command, environment variables, test accounts,
  troubleshooting, credits (Brief p.7, p.9–10; M1–M4 hand-off notes).
- `docs/`: architecture, API reference with real examples, ERD and class diagram, per-app notes, test
  plan, this log, and the AI-use record (M4 "Deliver the ERD, main-model class diagram, architecture,
  migration and seed instructions, and troubleshooting notes").

## 7. QR signs and layout checks (website and admin app)

The Android app was put on hold so the website and the admin app could be finished first.

| Change | Requirement |
| --- | --- |
| Website: printable QR sign page `/places/{id}/sign` (`SignPage`, `QrCode`), with a warning when the address is `localhost`, and print styles that leave only the sign; API fallback route for it | M1 "Own … the public destination for attraction QR codes"; "Generate the QR code from the full /places/{id} URL on the demo host" |
| Admin app: *View on website* and *QR sign* buttons for published listings; `GALLEFORT_WEBSITE_URL` setting (`WebsiteAddress`); `IDialogService.OpenInBrowser` | M3 final hand-off "Show an approved edit reaching both tourist apps"; M1 QR codes |
| `qrcode-generator` 2.0.4 (MIT, no dependencies) added to the website | – |
| 10 tests for the website address setting | – |
| Every page checked at 360, 768 and 1280 px, plus a contrast calculation for every colour pair | M1 M3 milestone "Verify every page at 360, 768 and 1280 px … 4.5:1 text contrast" |
| README: QR demo steps and URL | M1 hand-off "Document the web start command, base URL and QR demo URL in the README" |

## Requirement status (Plan, "Team split and required features")

| Member | Feature | Status |
| --- | --- | --- |
| 1 | Six pages: home, hotels, attractions, food, details, contact | Done |
| 1 | Featured listings, search and filters, galleries, embedded maps, enquiry form, React component | Done |
| 1 | Tested at 360, 768, 1280 px | Done by script (see [testing.md](testing.md)); **repeat once on a real phone** |
| 1 | QR code sign | Done: `/places/{id}/sign`, opened from the admin app with *QR sign*; **scan test on a phone still to do** |
| 2 | MAUI app, eight screens, registration, favourites, nearby, reviews, call/email | **Not started, on hold** while the website and admin app are finished: API ready, plan in [android-app.md](android-app.md) |
| 3 | Six or more views: login, dashboard, three managers, moderation | Done (plus enquiries and staff accounts) |
| 3 | Roles, staff management, counts, validated edits and deletion, approval and hiding, featured, photo upload/removal, enquiries | Done |
| 3 | Published Windows folder | Command documented and checked |
| 4 | Shared models, DbContext, migrations, seed, authentication | Done |
| 4 | API contract | Done and tested |
| 4 | Figma design system, personas, flows | **Outside the code**: team task |
| All | Usability test with three outside users, report, video | **Team task** |
| All | Git commits from all four members | **Team task**: each member should commit their own part |
