# Visitor API reference

Base URL: `http://localhost:5000/api` on the demo computer (`http://10.0.2.2:5000/api` from the
Android emulator). It is used by the website and the Android app. The WPF admin app does **not** use it.

This contract follows the Member 4 sheet ("API contract and handoff") and report §7. Every example
below was captured from the running API against the seeded demo database.

## Conventions

- JSON bodies with **camelCase** fields. Send `Content-Type: application/json`.
- Listing IDs are stable integers. Categories are `hotel`, `attraction`, `food`. Prices are whole LKR.
- Times are UTC in ISO 8601 with a `Z` suffix. Opening hours are **minutes after midnight, Galle time**
  (UTC+05:30), for example `660` = 11:00.
- Errors use [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457)
  (`application/problem+json`). Validation failures (400) add an `errors` object keyed by field name, so
  clients can show each message next to its input.
- Protected routes need `Authorization: Bearer <accessToken>` from register or login.
- Only **published** listings, their photos and their **published** reviews are ever returned. Drafts,
  pending, hidden, deleted and missing listings all return 404, so a client cannot tell them apart.

| Status | Meaning |
| --- | --- |
| 200 / 201 / 204 | Success (201 = created, 204 = no body) |
| 400 | Invalid input; see `errors` |
| 401 | Missing, invalid, expired or revoked token, or wrong email/password |
| 404 | Listing or photo is not public, or does not exist |
| 409 | Email already registered, or listing already reviewed by this visitor |
| 429 | Rate limit hit; wait for the number of seconds in `Retry-After` |

## Endpoints

| Method | Path | Auth | Rate limit | Purpose |
| --- | --- | --- | --- | --- |
| GET | `/listings` | – | – | Browse and filter published listings |
| GET | `/listings/{id}` | – | – | Listing detail with photos and published reviews |
| GET | `/photos/{id}` | – | – | Photo bytes (JPEG) |
| POST | `/enquiries` | – | 5 per 10 min per IP | Send a message to the Tourism Board |
| POST | `/auth/register` | – | 10 per min per IP | Create a visitor account and sign in |
| POST | `/auth/login` | – | 10 per min per IP | Sign in as a visitor |
| POST | `/auth/logout` | Bearer | – | Revoke the current token |
| GET | `/favourites` | Bearer | – | The visitor's saved listings |
| PUT | `/favourites/{id}` | Bearer | – | Save a listing (idempotent) |
| DELETE | `/favourites/{id}` | Bearer | – | Remove a saved listing (idempotent) |
| POST | `/listings/{id}/reviews` | Bearer | 10 per 10 min per visitor | Submit a review for moderation |

---

### GET /listings

Query parameters (all optional):

| Name | Type | Rule |
| --- | --- | --- |
| `category` | `hotel` \| `attraction` \| `food` | |
| `q` | text, ≤ 80 chars | Case-insensitive "contains" match on the title |
| `minPrice`, `maxPrice` | integer LKR ≥ 0 | Matches listings whose price **range overlaps** the requested range |
| `minRating` | number 1–5 | Average of published reviews; unrated listings are excluded when set |
| `featured` | `true` | Featured listings only (home page) |
| `diet` | `vegetarian` \| `vegan` \| `halal` | Food only |
| `openNow` | `true` | Open at the current time in Galle, including overnight hours such as 18:00–01:00 |
| `page` | 1–10000 | Default 1 |
| `pageSize` | 1–50 | Default 20 |

```http
GET /api/listings?category=food&diet=vegetarian&pageSize=1
```

```json
{
  "items": [
    {
      "id": 16, "category": "food", "title": "Night Market Kottu Cart",
      "address": "Near the Old Gate, Galle", "minPrice": 500, "maxPrice": 1500,
      "rating": 4, "isFeatured": false, "leadPhoto": null
    }
  ],
  "total": 3, "page": 1, "pageSize": 1
}
```

`leadPhoto`, when present, has the same shape as an item in `photos` below. `rating` is `null` for a
listing with no published reviews.

Invalid filters:

```http
GET /api/listings?category=castle&minRating=9
```

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "category": ["Choose hotel, attraction or food."],
    "minRating": ["Enter a rating from 1 to 5."]
  }
}
```

### GET /listings/{id}

```http
GET /api/listings/3
```

```json
{
  "listing": {
    "id": 3, "category": "food", "title": "Pedlar Street Kitchen",
    "address": "Pedlar Street, Galle Fort", "minPrice": 1500, "maxPrice": 4000,
    "rating": 4.5, "isFeatured": true, "leadPhoto": null
  },
  "description": "A sample café for a rice-and-curry lunch and a cool drink after a walk through the Fort.",
  "latitude": 6.0268, "longitude": 80.2175,
  "phone": null, "email": null,
  "hotelStars": null, "facilities": null,
  "entryFee": null,
  "opensAtMinute": 660, "closesAtMinute": 1260,
  "cuisine": "Sri Lankan", "menuHighlights": "Pumpkin curry, hoppers, lime soda",
  "dietTags": "vegetarian,vegan",
  "photos": [],
  "reviews": [
    { "author": "Priya (sample)", "rating": 4,
      "comment": "Good food and friendly staff. It gets busy after one o'clock.",
      "createdAtUtc": "2026-12-01T13:50:01.5359983Z" }
  ]
}
```

Category fields: hotels use `hotelStars` and `facilities`; attractions use `entryFee` (0 = free) and
opening hours; food uses opening hours, `cuisine`, `menuHighlights` and `dietTags` (comma-separated).
Fields for other categories are `null`.

A photo item (from listing 1):

```json
{
  "url": "/api/photos/1",
  "altText": "Galle Lighthouse behind the Fort's seaside ramparts",
  "credit": "Galle Lighthouse 1 by Philip Nalangan, resized",
  "licenseUrl": "https://creativecommons.org/licenses/by/4.0/",
  "sourceUrl": "https://commons.wikimedia.org/wiki/File:Galle_Lighthouse_1.jpg"
}
```

`url` is relative: the Android app must resolve it against the API host. Show `credit` with a link to
`licenseUrl` wherever the photo appears. Review `author` is the reviewer's display name, never an email.

A listing that is not published, or does not exist:

```http
GET /api/listings/19      → 404 (19 is a draft)
```

### GET /photos/{id}

Returns `image/jpeg` bytes with `X-Content-Type-Options: nosniff`, or 404 if the photo's listing is
not published. The file is located by the generated name stored in the database, never from the URL.

### POST /enquiries

```http
POST /api/enquiries
Content-Type: application/json

{ "name": "Sample Visitor", "email": "visitor@example.test", "message": "Is the lighthouse open on Sundays?" }
```

`201 Created` with no body. Rules: name 1–120 characters, a valid email, message 1–2,000 characters.

```json
{
  "status": 400,
  "title": "One or more validation errors occurred.",
  "errors": {
    "name": ["Enter a name of up to 120 characters."],
    "email": ["Enter a valid email address."],
    "message": ["Enter a message of up to 2,000 characters."]
  }
}
```

The sixth enquiry from one address within 10 minutes returns `429` with a `Retry-After` header.

### POST /auth/register

Creates a **Visitor** account (registration can never create staff) and signs it in.

```http
POST /api/auth/register
Content-Type: application/json

{ "email": "nimali@example.test", "password": "a-long-visitor-passphrase", "displayName": "Nimali" }
```

`displayName` is optional (up to 40 characters); it is the name shown next to the visitor's reviews.
Passwords need 15–128 characters.

```json
201 Created
{ "accessToken": "a8y1BpMs9-NhN5fx9JDHhG-iMwVBoebpHpcDvRbViiY", "expiresAtUtc": "2026-12-09T15:07:53.1505853Z" }
```

```json
409 Conflict
{ "status": 409, "title": "An account with this email already exists. Sign in instead." }
```

Emails are compared case-insensitively after trimming.

### POST /auth/login

```http
POST /api/auth/login
Content-Type: application/json

{ "email": "visitor@example.test", "password": "…" }
```

`200 OK` with the same body as register. Every failure (unknown email, wrong password, disabled account,
or a **staff** account) returns the same response, so it does not reveal which accounts exist:

```json
401 Unauthorized
{ "status": 401, "title": "The email or password is incorrect." }
```

Tokens last **45 minutes**. There is no refresh token: when a protected call returns 401, ask the visitor
to sign in again. Store the token in MAUI `SecureStorage` and delete it on sign-out.

### POST /auth/logout

`204 No Content`. The token stops working immediately.

### GET /favourites

```json
200 OK
[
  { "id": 5, "category": "attraction", "title": "Dutch Reformed Church", "address": "Church Street, Galle Fort",
    "minPrice": 0, "maxPrice": 0, "rating": 5, "isFeatured": true, "leadPhoto": null }
]
```

Saved listings that have since been hidden or deleted are left out.

### PUT /favourites/{id} and DELETE /favourites/{id}

Both return `204` and are idempotent: saving twice or removing something not saved is not an error.
`PUT` returns `404` if the listing is not public.

### POST /listings/{id}/reviews

```http
POST /api/listings/5/reviews
Authorization: Bearer <accessToken>
Content-Type: application/json

{ "rating": 5, "comment": "Beautiful and quiet in the morning." }
```

```json
201 Created
{ "status": "pending" }
```

The review is **Pending**: it is not shown or counted until an administrator publishes it in the admin
app. Tell the visitor that it is awaiting moderation.

| Case | Response |
| --- | --- |
| Rating not 1–5 or comment not 1–1,000 characters | `400` with `errors.rating` / `errors.comment` |
| This visitor already reviewed this listing | `409` "You have already reviewed this place." |
| Listing not public | `404` |
| No or expired token | `401` "Sign in again to continue." |

## Sample requests (PowerShell)

```powershell
$api = "http://localhost:5000/api"
Invoke-RestMethod "$api/listings?category=attraction&minRating=4"
$token = (Invoke-RestMethod "$api/auth/login" -Method Post -ContentType application/json `
    -Body '{"email":"visitor@example.test","password":"<GALLEFORT_DEMO_VISITOR_PASSWORD>"}').accessToken
Invoke-RestMethod "$api/favourites/1" -Method Put -Headers @{ Authorization = "Bearer $token" }
Invoke-RestMethod "$api/favourites" -Headers @{ Authorization = "Bearer $token" }
```
