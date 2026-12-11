# Data model

All entity classes, `AppDbContext` and the migrations are in `src/GalleFort.Shared`. The database is
SQLite, created code-first with EF Core 10 migrations (Member 4 sheet, "Solution and data model";
report §8–9).

## Entity-relationship diagram

```mermaid
erDiagram
    USER ||--o{ REVIEW : writes
    USER ||--o{ FAVOURITE : saves
    USER ||--o{ VISITOR_SESSION : "signs in with"
    USER ||--o{ AUDIT_EVENT : "performs (staff)"
    LISTING ||--o{ PHOTO : has
    LISTING ||--o{ REVIEW : receives
    LISTING ||--o{ FAVOURITE : "saved as"
    LISTING |o--o{ AUDIT_EVENT : "subject of"

    USER {
        int Id PK
        string NormalizedEmail UK "trimmed, upper-case"
        string DisplayName "public alias for reviews"
        string PasswordHash "Identity PasswordHasher"
        int Role "0 Visitor, 1 Editor, 2 Administrator"
        bool IsDisabled
    }
    LISTING {
        int Id PK
        int Category "0 Hotel, 1 Attraction, 2 Food"
        int Status "0 Draft, 1 Pending, 2 Published, 3 Hidden"
        string Title
        string SearchTitle "upper-case copy for search"
        string Description
        string Address
        double Latitude "nullable until publication"
        double Longitude
        string Phone
        string Email
        int MinPrice "LKR"
        int MaxPrice "LKR"
        int HotelStars "hotel"
        string Facilities "hotel"
        int EntryFee "attraction"
        int OpensAtMinute "attraction, food; Galle time"
        int ClosesAtMinute "attraction, food"
        string Cuisine "food"
        string MenuHighlights "food"
        string DietTags "food; vegetarian,vegan,halal"
        bool IsFeatured
        guid Version "concurrency token"
        datetime DeletedAtUtc "soft delete"
    }
    PHOTO {
        int Id PK
        int ListingId FK
        string StorageName UK "generated .jpg name"
        string AltText
        string Credit
        string LicenseUrl
        string SourceUrl
        int DisplayOrder
    }
    REVIEW {
        int Id PK
        int ListingId FK
        int UserId FK
        int Rating "1 to 5"
        string Comment "max 1000"
        int Status "0 Pending, 1 Published, 2 Hidden"
        datetime CreatedAtUtc
    }
    FAVOURITE {
        int UserId PK, FK
        int ListingId PK, FK
        datetime CreatedAtUtc
    }
    VISITOR_SESSION {
        int Id PK
        int UserId FK
        blob TokenHash UK "SHA-256 of the bearer token"
        datetime CreatedAtUtc
        datetime ExpiresAtUtc
        datetime RevokedAtUtc
    }
    ENQUIRY {
        int Id PK
        string Name
        string Email
        string Message
        datetime CreatedAtUtc
    }
    AUDIT_EVENT {
        int Id PK
        int ActorId FK
        int ListingId FK "nullable"
        string TargetType "Listing, Photo, Review, User"
        int TargetId
        string Action
        datetime CreatedAtUtc
    }
```

`Enquiry` stands alone: website enquiries are not linked to an account.

## Main classes

```mermaid
classDiagram
    direction LR
    class DataStore {
        +string DatabasePath
        +string MediaDirectory
        +FromEnvironment() DataStore
        +CreateDbContext() AppDbContext
        +VerifyAsync()
    }
    class AppDbContext {
        +DbSet~Listing~ Listings
        +DbSet~Photo~ Photos
        +DbSet~Review~ Reviews
        +DbSet~User~ Users
        +DbSet~Favourite~ Favourites
        +DbSet~VisitorSession~ VisitorSessions
        +DbSet~Enquiry~ Enquiries
        +DbSet~AuditEvent~ AuditEvents
    }
    class Listing {
        +int Id
        +ListingCategory Category
        +ListingStatus Status
        +string Title
        +bool IsFeatured
        +Guid Version
        +List~Photo~ Photos
        +List~Review~ Reviews
    }
    class User {
        +int Id
        +string NormalizedEmail
        +string DisplayName
        +UserRole Role
        +bool IsDisabled
    }
    class IListingQueryService {
        <<interface>>
        +BrowseAsync(BrowseFilter) PageResult~ListingSummary~
        +DetailAsync(id) ListingDetail
        +PhotoNameAsync(id) string
    }
    class IStaffListingService {
        <<interface>>
        +SignInAsync(email, password) StaffSession
        +CountsAsync(session) CatalogueCounts
        +BrowseAsync(session, StaffListingFilter)
        +SaveAsync(session, Listing) Listing
        +ApplyAsync(session, id, version, ListingAction)
        +EnquiriesAsync(session, take)
    }
    class IReviewModerationService {
        <<interface>>
        +ListAsync(session, ReviewStatus?)
        +SetStatusAsync(session, id, ReviewStatus)
    }
    class IStaffAccountService {
        <<interface>>
        +ListAsync(session)
        +CreateAsync(session, NewStaffAccount)
        +SetRoleAsync(session, id, role)
        +SetDisabledAsync(session, id, disabled)
        +ResetPasswordAsync(session, id, password)
    }
    class IPhotoLibrary {
        <<interface>>
        +ListAsync(session, listingId)
        +AddAsync(session, listingId, version, PhotoUpload) Guid
        +RemoveAsync(session, photoId, version) Guid
    }
    class IVisitorAccountService {
        <<interface>>
        +RegisterAsync(VisitorRegistration) VisitorToken
        +SignInAsync(VisitorCredentials) VisitorToken
        +ValidateAsync(token) int?
        +RevokeAsync(token)
    }
    class IVisitorActionService {
        <<interface>>
        +FavouritesAsync(userId)
        +SaveFavouriteAsync(userId, listingId) bool
        +RemoveFavouriteAsync(userId, listingId)
        +SubmitReviewAsync(userId, listingId, ReviewInput) ReviewOutcome
    }
    class StaffGuard {
        <<static>>
        +RequireStaffAsync(db, session, administrator)
        +RequireCanEdit(user, listing)
        +Audit(...)
    }
    DataStore ..> AppDbContext : creates
    AppDbContext --> Listing
    AppDbContext --> User
    IStaffListingService ..> StaffGuard
    IReviewModerationService ..> StaffGuard
    IStaffAccountService ..> StaffGuard
    IPhotoLibrary ..> StaffGuard
    IListingQueryService ..> DataStore
    IVisitorAccountService ..> DataStore
```

Implementations: `ListingQueries`, `StaffCatalogue`, `ReviewModeration`, `StaffAccounts`, `PhotoLibrary`,
`VisitorAccounts`, `VisitorActions`. Each takes an `IDbContextFactory<AppDbContext>` (the `DataStore`)
and a `TimeProvider`, so tests can fix the clock.

## Rules enforced by the database

| Constraint | Rule |
| --- | --- |
| `CK_Listings_Price` | `MinPrice >= 0 AND MaxPrice >= MinPrice` |
| `CK_Listings_State` | Category 0–2, Status 0–3 |
| `CK_Listings_Featured` | Only a published, non-deleted listing can be featured |
| `CK_Listings_Position` | Both coordinates or neither; within ±90 / ±180; a published listing must have them |
| `CK_Reviews_Rating` | Rating 1–5 |
| `CK_Reviews_Status` | Status 0–2 |
| `CK_Users_Role` | Role 0–2 |
| Unique `Users.NormalizedEmail` | One account per email |
| Unique `(Reviews.UserId, ListingId)` | One review per visitor per listing |
| Key `(Favourites.UserId, ListingId)` | One favourite per visitor per listing |
| Unique `Photos.StorageName`, `VisitorSessions.TokenHash` | No collisions |
| Foreign keys (enforced: `Foreign Keys=True` in the connection string) | No orphan photos, reviews, favourites, sessions or audit rows |

The services check the same rules first and return readable messages; the constraints are the last line
of defence if a bug or a manual edit gets past them.

## Visibility rule

A listing is public when `Status = Published` and `DeletedAtUtc IS NULL`
(`ListingQueries.PublicListings`). Everything the API returns, including favourites and photos, goes
through that one predicate. The public rating is the average of **published** reviews only.

## Migrations

| Migration | Adds |
| --- | --- |
| `20261205151701_InitialCatalogue` | Listings, photos, reviews, users, enquiries, audit events, constraints |
| `20261209134740_VisitorAccountsAndModeration` | `User.DisplayName`, favourites, visitor sessions, review status and role constraints, audit `TargetType`/`TargetId` (with a data update that fills them for existing listing events) |

Apply them with the setup command (`dotnet run --project src/GalleFort.Api -- --setup`), which calls
`Database.MigrateAsync()`. To add one after changing a model:

```powershell
dotnet tool restore
dotnet ef migrations add <Name> --project src/GalleFort.Shared --startup-project src/GalleFort.Api
dotnet ef migrations has-pending-model-changes --project src/GalleFort.Shared --startup-project src/GalleFort.Api
```

`DesignTimeDbFactory` (in the API project) lets the EF tools build the context with the same
`GALLEFORT_DB_PATH` resolution as the apps. Both apps refuse to start if the database's applied migrations differ from the build's.

SQLite stores `DateTime` as text without a time zone. A model convention in `AppDbContext` marks every
`DateTime` as UTC when it is read, so API responses carry a `Z` suffix.

## Seed data (`DemoSetup.cs`)

The seed is repeatable: it inserts rows by fixed ID only if they are missing, inside one transaction.

| ID | Listing | Category | Status | Exercises |
| --- | --- | --- | --- | --- |
| 1 | Galle Lighthouse | Attraction | Published, featured | Photo with credit, free entry |
| 4–10 | Old Gate Walk, Dutch Reformed Church (featured), National Maritime Museum (fee 1,500), Fort Ramparts and Flag Rock, Unawatuna Beach, Jungle Beach, Galle Harbour | Attraction | Published | Real landmarks; locations inside and outside the Fort |
| 2 | Rampart Courtyard Stay | Hotel | Published, featured | Price range 11,500–19,500 |
| 11–13 | Lighthouse Lane Villa, Church Street Guest House, Unawatuna Palm Villa | Hotel | Published | Prices 6,500–48,000, 2–4 stars |
| 19 | Sea Street Homestay | Hotel | **Draft**, no coordinates | Hidden from the API; cannot be submitted until completed |
| 3 | Pedlar Street Kitchen | Food | Published, featured | Vegetarian + vegan, 11:00–21:00 |
| 14 | Leyn Baan Street Grill | Food | Published | Halal |
| 15 | Rampart Sunset Café | Food | Published | Vegetarian, early hours |
| 16 | Night Market Kottu Cart | Food | Published | **Overnight** hours 18:00–01:00 |
| 17 | Unawatuna Seafood Shack | Food | Published | No diet tags |
| 18 | Court Square Bakery | Food | **Pending** | Waiting for approval in the admin app |

Also seeded:

- **Accounts**: `admin@`, `editor@` and `visitor@example.test` when their `GALLEFORT_DEMO_*_PASSWORD` variable is set.
- **Sample reviewers**: three (`reviewer1..3@example.test`) with random, discarded passwords.
- **Reviews**: 12, covering Published, Pending and Hidden, so ratings, the moderation queue and the rating filter all have data.
- **Enquiries**: two sample ones.
- **Photo**: the CC BY 4.0 lighthouse photo, copied from `src/GalleFort.Api/Fixtures`.

Hotels, restaurants, people, reviews and enquiries are all invented, as the brief requires (p.10).
