# AI use record

The brief (p.10, "Use of AI tools") says: *"AI assistants may be used for learning and debugging. Every
use for writing code, text or designs must be listed in the report, and each student must be able to
explain every line they submit. Code a student cannot explain in the viva will not be credited."*

This file records AI use so it can be copied into the report. Add a row whenever an AI tool writes or
substantially changes code, text or designs.

## Record

| Date | Tool | Who used it | What the AI produced | Files | Reviewed by |
| --- | --- | --- | --- | --- | --- |
| 2026-12-09 | Claude Code (Anthropic, model Claude Opus 5.5) | _name_ | Scanned the codebase and listed problems | – (advice only) | |
| 2026-12-09 | Claude Code | _name_ | Fixed lost UTF-8 characters and the Alt+S save problem; added `.editorconfig` | `src/GalleFort.Web/app.jsx`, `src/GalleFort.Admin/MainWindow.xaml`, `.editorconfig` | |
| 2026-12-09 | Claude Code | _name_ | Wrote visitor accounts, sessions, favourites, reviews, moderation, staff accounts, photo library, permission guard and account rules; changed models, `AppDbContext` and the generated migration | `src/GalleFort.Shared/*` (AccountRules, StaffGuard, StaffCatalogue, ReviewModeration, StaffAccounts, PhotoLibrary, VisitorAccounts, VisitorActions, Favourite, VisitorSession, User, Review, AuditEvent, AppDbContext, ListingQueries, CatalogueContracts, DataStore, Migrations/20261209134740_*) | |
| 2026-12-09 | Claude Code | _name_ | Wrote visitor endpoints, bearer-token handler, rate limits and content-root fix; rewrote the demo seed | `src/GalleFort.Api/*` (Program, CatalogueEndpoints, VisitorEndpoints, VisitorTokenHandler, DemoSetup) | |
| 2026-12-09 | Claude Code | _name_ | Restructured the WPF app into an MVVM shell with seven screens, styles, commands, dialogs and an image sanitizer | `src/GalleFort.Admin/**` | |
| 2026-12-09 | Claude Code | _name_ | Showed review authors and field errors on the website | `src/GalleFort.Web/app.jsx` | |
| 2026-12-09 | Claude Code | _name_ | Wrote the integration test project | `tests/GalleFort.Tests/**` | |
| 2026-12-09 | Claude Code | _name_ | Wrote the README and all files in `docs/` | `README.md`, `docs/*.md` | |
| 2026-12-09 | Claude Code | _name_ | Wrote the QR sign page and its print styles; added the `qrcode-generator` package and the API route | `src/GalleFort.Web/app.jsx`, `src/GalleFort.Web/styles.css`, `src/GalleFort.Web/package.json`, `src/GalleFort.Api/Program.cs` | |
| 2026-12-09 | Claude Code | _name_ | Added *View on website* and *QR sign* to the admin app, the website address setting and its tests | `src/GalleFort.Admin/Infrastructure/WebsiteAddress.cs`, `DialogService.cs`, `ViewModels/AdminServices.cs`, `ViewModels/ListingManagerViewModel.cs`, `Views/ListingManagerView.xaml`, `App.xaml.cs`, `tests/GalleFort.Tests/WebsiteAddressTests.cs` | |
| 2026-12-09 | Claude Code | _name_ | Ran the 360/768/1280 px screenshot checks, contrast calculation and QR decoding; updated the docs | `docs/*.md`, `README.md` | |

Fill in **Who used it** and **Reviewed by** with the team member responsible for each part. The member
who owns a part (M1 website, M2 Android, M3 admin app, M4 shared library and API) must read and
understand that code before the viva.

## Before the viva

For each file you own, make sure you can explain:

- what each class and method does, and why it is in that project (Shared, Api or Admin);
- the security choices (password hashing, token hashing, rate limits, image re-encoding, role checks in
  services) and the alternatives (see [architecture.md](architecture.md));
- how to make a small change live, for example adding a filter, a field or a validation rule.
  The brief says members may be asked to do this in the viva.

The tests in `tests/GalleFort.Tests` are a quick way to explore the behaviour: change a rule, run
`dotnet test`, and see which test fails and why.
