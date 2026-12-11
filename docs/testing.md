# Testing

## Automated tests

```powershell
dotnet test
```

The project `tests/GalleFort.Tests` (xUnit v3) has **38 tests**. They take about 10 seconds and need no
setup: `TestDatabase` creates a seeded SQLite database in a temporary folder, sets its own demo
passwords, and runs the same `DemoSetup` as the real setup command. API tests host the real API in memory
with `WebApplicationFactory<Program>`. Staff tests call the shared services that the WPF view models use,
so they exercise the admin app's rules without driving the UI.

Every test creates its own uniquely named rows, so tests can run in parallel. Each API test class gets
its own host, so rate limits in one class do not affect another.

| Class | Test | Requirement checked |
| --- | --- | --- |
| `CatalogueApiTests` | Browse returns only published listings | Visibility rule (Member 4) |
| | Browse filters by category, diet and featured | Filters (Members 1, 4) |
| | Price filter matches overlapping ranges | "Treat the price filter as matching overlapping ranges" (Member 4) |
| | Invalid filters return 400 with field errors | Error conventions (Member 4, report §7) |
| | Detail shows published reviews by alias only, with UTC times | Privacy (report §11), moderation |
| | Detail of a pending, draft or missing listing is 404 (3 cases) | "404 for missing, hidden or unpublished" (Member 4) |
| | Photo of a published listing is served as JPEG with `nosniff` | Media (Member 4, report §11) |
| | Enquiry is accepted (201), and invalid fields are reported (400) | Contact form (Members 1, 4) |
| `OpenNowApiTests` | Open-now uses Galle time and handles overnight hours, with a fixed clock | "Evaluate opening hours in Galle local time" (Member 4) |
| `RateLimitTests` | The sixth enquiry in 10 minutes gets 429 with `Retry-After` | Report §10 |
| `AuthApiTests` | Register returns a token; a duplicate email (any case) is 409 | Registration (Member 4) |
| | Register rejects a short password and a bad email | Password policy (report §6) |
| | Login accepts a visitor; a wrong password and a **staff** login get the same 401 | Visitor-only API, no account enumeration (report §6) |
| | Logout revokes the token | Sessions (report §6) |
| `VisitorActionApiTests` | Protected routes need a valid token | 401 rule (Member 4) |
| | Favourites are idempotent and limited to public listings | "save and remove a listing idempotently" (Member 4) |
| | A review is Pending, one per visitor, validated, and 404 for drafts | Reviews (Members 2, 4) |
| `StaffWorkflowTests` | Editor drafts and submits; administrator publishes, features, hides (clears featured) and returns to draft | Workflow and roles (Member 3) |
| | Submitting an incomplete draft says what is missing | Validation (Member 3) |
| | A stale version is rejected | Concurrency (report §9) |
| | Invalid input gives a readable message | Validation (Member 3) |
| | A review posted through the API appears in the moderation queue; editors cannot publish it; once an administrator does, the website shows it | Cross-app flow (Project Plan demo) |
| `StaffAccountTests` | Editors cannot manage accounts; the last admin is protected; duplicate emails and weak passwords are refused; disabling takes effect on the next action | Staff management (Member 3) |
| | Disabling a visitor revokes their API session | Report §6 |
| `PhotoLibraryTests` | A 3000 × 1500 PNG is stored as a clean JPEG at 2000 px; a stale version cannot remove it; removal deletes the file | Photo upload and removal (Member 3, report §11) |
| | Non-images, fake JPEGs, missing credits and `http://` links are rejected | Upload validation (Member 3) |
| `WebsiteAddressTests` | `GALLEFORT_WEBSITE_URL`: empty means `http://localhost:5000`; a path is trimmed to the site root (4 cases) | QR sign and "View on website" open the right address (Member 1 QR, Member 3) |
| | Addresses without `http`/`https`, `file:` and `ftp:` links, and addresses with a password are refused (5 cases) | Only web pages are ever opened from the admin app |
| | `places/{id}/sign` is built under the site root | QR sign link |

## Checks run by hand while building

These were run on 2026-12-09 on the development machine.

| Check | Result |
| --- | --- |
| `dotnet build GalleFort.slnx`: 0 warnings, 0 errors | Pass |
| Setup run twice on the same database: no errors, no duplicates | Pass |
| Admin app started with UI Automation: signed in as administrator, opened Dashboard, Attractions (selected a listing), Reviews, Staff accounts and Food; screenshots checked | Pass |
| Admin app started with a missing database: shows "Run the API with --setup first…" and closes | Pass |
| Website home and listing detail rendered in headless Edge at 1280 px; reviewer names and special characters (–, ·, …, é) display correctly | Pass |
| Published API (`dotnet publish`) started from a different folder still serves the website | Pass (after a fix) |
| `dotnet ef migrations has-pending-model-changes`: none | Pass |
| All six pages, the QR sign page, a pending listing (`/places/18`) and a search with no results, each at 360, 768 and 1280 px (27 screenshots through Edge's DevTools protocol with device emulation, because a headless window cannot be narrower than about 500 px). A script also checked every element for horizontal overflow | Pass: no overflow at any width; filters stack at 360 px; two card columns at 768 px |
| Text contrast of every colour pair in `styles.css`, by the WCAG formula | Pass: lowest is 5.37:1 (muted text on the footer); focus ring 5.71:1 |
| QR sign: the code in the screenshots at all three widths decoded with a separate QR reader (jsQR) gives exactly `http://127.0.0.1:5191/places/1` | Pass |
| QR sign printed to PDF: one page, only the sign (no header, footer or controls), white background | Pass (after a fix) |
| Admin app with UI Automation: *View on website* and *QR sign* are enabled for all 17 published listings and disabled for the draft and the pending listing | Pass |

## Manual acceptance checklist

Run these before the M3 review and the final demo. They come from the member sheets and the Project
Plan's demo script; tick them off in the report's testing section.

**Website (Member 1)**

- [x] Every page at 360, 768 and 1280 px: no horizontal scrolling, filters stack on phones (checked by script, see above; repeat once on a real phone).
- [ ] Keyboard only: Tab through header, filters, cards, gallery links and the contact form; focus is always visible.
- [x] Text contrast at least 4.5:1 (calculated for every colour pair, see above).
- [ ] Contact form: empty fields, invalid email, then a valid send; the input is kept after an error and cleared after success.
- [ ] A search with no results shows the empty message.
- [ ] A broken image falls back to the category mark (rename a file in the photo folder to try it).
- [ ] With the API stopped, pages show the connection error and *Try again* works after restarting it.
- [ ] Publish and then hide a listing in the admin app: its card and its direct `/places/{id}` URL follow the change.
- [ ] Print a QR sign from `http://<LAN address>:5000/places/{id}/sign` and scan it with a phone on the demo network: the place's page opens (README, "QR sign demo").

**Admin app (Member 3)**

- [ ] Both roles: the editor cannot publish, hide, feature, delete, moderate or open Staff accounts.
- [ ] Missing title, invalid prices, invalid coordinates, bad opening times: each shows a clear message.
- [ ] Double-clicking Save creates only one listing (buttons are disabled while busy).
- [ ] Upload a photo, see it on the website; remove it, see it gone from the API.
- [ ] Try uploading a renamed text file: it is refused.
- [ ] Delete asks for confirmation; the listing disappears from the website.
- [ ] Keyboard only: access keys (Alt+D, Alt+S, …) and Tab order work on every screen.
- [ ] A review from the app or API appears under Reviews → Pending, and a website enquiry appears under Enquiries.
- [ ] With `GALLEFORT_WEBSITE_URL` set to the network address, *QR sign* on a published attraction opens a sign whose code works on a phone.

**End-to-end demo (Project Plan, "Demo and submission")**

- [ ] Admin: show both roles, add an attraction, show validation, upload a photo, approve it, mark it featured.
- [ ] Website: find it with search and filters, open its gallery and map, send an enquiry, see it in the admin app.
- [ ] Android: find the same listing, save it, use nearby search, submit a review, then moderate it in the admin app.
