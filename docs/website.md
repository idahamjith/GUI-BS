# Tourist website

The public site, in `src/GalleFort.Web`: HTML5, CSS, JavaScript modules and React 19, bundled by Vite
(Member 1 sheet; Project Plan, Member 1). `npm run build` writes the finished site into
`src/GalleFort.Api/wwwroot`, and the API serves it from the same origin as `/api`, so no CORS setup is
needed.

```powershell
cd src/GalleFort.Web
npm ci
npm run build
cd ../..
dotnet run --project src/GalleFort.Api    # then open http://localhost:5000
```

## Pages and routes

| Route | Page | Data |
| --- | --- | --- |
| `/` | Home: hero photo with credit, three category entry cards, featured places | `GET /api/listings?featured=true` |
| `/hotels`, `/attractions`, `/food` | Browse one category with filters and paging | `GET /api/listings?category=…` |
| `/places/{id}` | Detail: photo gallery with credits, visit information, description, map, published reviews with reviewer name | `GET /api/listings/{id}` |
| `/contact` | Enquiry form | `POST /api/enquiries` |
| `/places/{id}/sign` | Printable QR sign for a published place (for Tourism Board staff; not linked from public pages) | `GET /api/listings/{id}` |
| anything else | "Page unavailable" | – |

The API has a fallback route for each of these paths, so a refresh or a shared link (or a QR code to
`/places/{id}`) loads the page directly.

## Files

| File | Contents |
| --- | --- |
| `index.html` | Page shell and the root element |
| `api.js` | `request()` wraps `fetch`, turns problem-details errors into `ApiError` (with `status` and per-field `fields`), and gives a friendly message when the network fails. `browse()` and `sendEnquiry()` build the calls. |
| `app.jsx` | React components (below) |
| `styles.css` | Design tokens as CSS custom properties (same colours as the admin app), Grid for card layouts, Flexbox for controls |

## Components (`app.jsx`)

| Component | Role |
| --- | --- |
| `App` | Reads the path, sets the document title, picks the page |
| `Header` | Brand, category navigation with `aria-current`, contact link |
| `Home` | Hero, category cards, featured listings |
| `BrowsePage` | **The main React component**: one filter state (search, price range, minimum rating; diet and "open now in Galle" on the food page), result count, result cards, paging, *Clear filters*. Filter values are written to the URL, so Back and shared links keep the search. |
| `ListingCard` | Card with lead photo or category mark, rating, price |
| `DetailPage` | Detail template for all three categories; only the fields that category uses are shown |
| `MapView` | OpenStreetMap embed from the coordinates, plus the text address and an "Open in OpenStreetMap" link in case the embed fails |
| `Photo`, `PhotoCredit` | Image with alt text; falls back to the category mark if the image fails to load; credit and licence links |
| `Contact` | Enquiry form with field-level errors |
| `SignPage`, `QrCode` | Printable QR sign (see [QR signs](#qr-signs)) |
| `Message` | Shared loading, error (with field messages) and *Try again* states |
| `useRequest` | Hook that loads data, cancels the previous request with `AbortController` when filters change, and waits briefly while the visitor is still typing |

## UI states

- **Loading:** "Loading places…" / "Loading this place…" in a `role="status"` region.
- **Empty:** a message with a prompt to clear filters.
- **Failure:** the API's message plus any field errors, and a *Try again* button. A network failure says
  "Could not connect. Check your connection and try again."
- **Missing, hidden or deleted listing:** a friendly "Place unavailable" page with a way back.
- **Broken image:** the category mark replaces it, so the layout does not break.
- **Contact form:** input is kept after a failed submission; each field shows its own error with
  `aria-invalid` and `aria-describedby`; the form clears only after the API returns 201.
- Result counts and form messages are announced through `role="status"` without moving keyboard focus.

## Accessibility and layout

- Semantic `header`, `nav`, `main` and `footer`; one `h1` per page.
- Visible `:focus-visible` outline on every interactive element.
- Text colours meet 4.5:1 contrast on the page backgrounds (see the colour tokens in `styles.css`).
- Every photo has descriptive alt text from the database; decorative marks are `aria-hidden`.
- Responsive breakpoints at 920 px (cards go from three columns to two, filters to two columns) and 600 px
  (header wraps, filters stack, everything single-column). The sheet's three widths were checked on
  2026-12-09 (see [testing.md](testing.md)):

  | Width | Cards | Filters | Detail page |
  | --- | --- | --- | --- |
  | 360 px (phone) | one column | stacked | one column |
  | 768 px (tablet) | two columns, more space per card | two columns | photo and description beside the visit panel |
  | 1280 px (desktop) | three columns | four columns, search widest | as tablet, wider |

## Security

The API sends a Content Security Policy that allows scripts, styles and images only from the site
itself and frames only from `https://www.openstreetmap.org`. React escapes all text, and the site uses
no `dangerouslySetInnerHTML`. Contact links are built with `encodeURIComponent` and a phone-number filter.

## QR signs

Each listing has a stable URL, `http://<demo host>:5000/places/{id}`. IDs are never reused, because
listings are soft-deleted, so a printed code always leads to the right place, or to "Place unavailable"
if the place is later hidden or deleted.

`/places/{id}/sign` shows a sign ready to print: the place's name and category, a QR code for its URL,
the URL in text, and "Scan for opening hours, the map and visitor reviews". *Print sign* prints only the
sign (the header, footer and controls are hidden by the print stylesheet). In the admin app, the
*QR sign* button opens this page for the selected published listing.

- **Which address goes in the code.** The code uses the address the page was opened from. Phones cannot
  reach `localhost` or `127.0.0.1`, so the page warns about these and lets staff type the computer's
  network address instead (find it with `ipconfig`, "IPv4 Address"). Opening the page from that
  address in the first place avoids the problem.
- **How the code is drawn.** `qrcode-generator` (MIT) computes the pattern; `QrCode` draws each dark
  square as part of one SVG path. No generated HTML is inserted, so the page keeps the "no
  `dangerouslySetInnerHTML`" rule. Error correction level Q lets the code scan even with about a quarter
  of it damaged or dirty, which suits an outdoor sign. It also has the 4-square white border the standard
  requires.
- **Only published places.** A hidden, draft or deleted place shows "QR signs can be made only for
  published places."

Demo: start the API with `-- --urls http://0.0.0.0:5000`, open `http://<LAN address>:5000/places/1/sign`,
and scan the code with a phone on the same network.
