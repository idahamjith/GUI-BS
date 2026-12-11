import React, { useEffect, useMemo, useState } from 'react';
import { createRoot } from 'react-dom/client';
import qrcode from 'qrcode-generator';
import { browse, request, sendEnquiry } from './api.js';
import './styles.css';

const categories = [
  { key: 'hotel', path: '/hotels', label: 'Stays', title: 'Hotels & stays', description: 'Guesthouses, courtyards and coastal retreats.', mark: '⌂' },
  { key: 'attraction', path: '/attractions', label: 'Attractions', title: 'Sights & landmarks', description: 'Ramparts, historic streets and sea views.', mark: '✦' },
  { key: 'food', path: '/food', label: 'Food & drink', title: 'Food & drink', description: 'Sri Lankan kitchens, cafés and local favourites.', mark: '☕︎' },
];

const money = new Intl.NumberFormat('en-LK', { style: 'currency', currency: 'LKR', maximumFractionDigits: 0 });
const date = new Intl.DateTimeFormat('en-LK', { dateStyle: 'medium', timeZone: 'Asia/Colombo' });

function price(listing) {
  if (!listing.maxPrice && listing.category === 'attraction') return 'Free entry';
  if (!listing.maxPrice) return 'Price on request';
  if (listing.minPrice === listing.maxPrice) return money.format(listing.minPrice);
  return money.format(listing.minPrice) + ' – ' + money.format(listing.maxPrice);
}

function useRequest(load, key, delay = 0) {
  const [state, setState] = useState({ loading: true });
  const [retry, setRetry] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setState({ loading: true });

    const timer = setTimeout(async () => {
      try {
        const value = await load(controller.signal);
        if (!controller.signal.aborted) setState({ value });
      } catch (error) {
        if (!controller.signal.aborted) setState({ error });
      }
    }, delay);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [key, retry]);

  return { ...state, retry: () => setRetry(count => count + 1) };
}

function Message({ state, loading = 'Loading places…' }) {
  if (state.loading) return <p className="notice" role="status">{loading}</p>;
  if (!state.error) return null;
  return <div className="notice error" role="alert">
    <p>{state.error.message}</p>
    {Object.keys(state.error.fields ?? {}).length > 0 && <ul>
      {Object.entries(state.error.fields).map(([name, messages]) => <li key={name}>{messages.join(' ')}</li>)}
    </ul>}
    <button className="button secondary" onClick={state.retry}>Try again</button>
  </div>;
}

function Header({ path }) {
  return <header className="site-header">
    <div className="shell header-inner">
      <a className="brand" href="/" aria-label="Galle Fort Tourism home">
        <span className="brand-mark" aria-hidden="true">G</span>
        <span>Galle Fort<small>Sri Lanka</small></span>
      </a>
      <nav aria-label="Main">
        {categories.map(category => <a key={category.key} href={category.path}
          aria-current={path === category.path ? 'page' : undefined}>{category.label}</a>)}
        <a className="contact-link" href="/contact" aria-current={path === '/contact' ? 'page' : undefined}>Contact</a>
      </nav>
    </div>
  </header>;
}

function Photo({ photo, className = '', eager = false }) {
  const [failed, setFailed] = useState(false);
  const valid = photo && /^\/api\/photos\/\d+$/.test(photo.url);
  return valid && !failed
    ? <img className={className} src={photo.url} alt={photo.altText} loading={eager ? 'eager' : 'lazy'} onError={() => setFailed(true)} />
    : null;
}

function LinkToSource({ href, children }) {
  if (!href?.startsWith('https://')) return children;
  return <a href={href} target="_blank" rel="noreferrer">{children}</a>;
}

function PhotoCredit({ photo }) {
  if (!photo?.credit) return null;
  return <span className="credit">
    <LinkToSource href={photo.sourceUrl}>{photo.credit}</LinkToSource>
    {photo.licenseUrl && <> · <LinkToSource href={photo.licenseUrl}>License</LinkToSource></>}
  </span>;
}

function ListingCard({ listing }) {
  const category = categories.find(item => item.key === listing.category);
  return <article className="listing-card">
    <div className={'card-photo ' + listing.category}>
      <span className="card-mark" aria-hidden="true">{category?.mark}</span>
      <Photo key={listing.leadPhoto?.url} photo={listing.leadPhoto} />
    </div>
    <div className="card-content">
      <div className="card-meta"><span>{category?.label}</span>
        {listing.rating != null && <span aria-label={listing.rating.toFixed(1) + ' out of 5'}>★ {listing.rating.toFixed(1)}</span>}
      </div>
      <h3><a href={'/places/' + listing.id}>{listing.title}</a></h3>
      <p>{listing.address}</p>
      <div className="card-price">{price(listing)} <span aria-hidden="true">→</span></div>
      <PhotoCredit photo={listing.leadPhoto} />
    </div>
  </article>;
}

function Home() {
  const featured = useRequest(signal => browse({ featured: true, pageSize: 50 }, signal), 'featured');
  const listings = featured.value?.items ?? [];
  const firstByCategory = categories.map(category => listings.find(listing => listing.category === category.key)).filter(Boolean);
  const hero = listings.find(listing => listing.category === 'attraction' && listing.leadPhoto)
    ?? listings.find(listing => listing.leadPhoto);
  return <>
    <section className="hero shell" aria-labelledby="home-title">
      <div className="hero-scene">
        <Photo key={hero?.leadPhoto?.url} photo={hero?.leadPhoto} className="hero-image" eager />
        <div className="hero-copy">
          <p className="eyebrow"><span aria-hidden="true">✦</span> Sri Lanka’s southern coast</p>
          <h1 id="home-title">Explore<br />Galle Fort.</h1>
          <p>Find a place to stay, walk the old ramparts and make time for a good meal.</p>
          <a href="/attractions" className="button primary">Discover attractions <span aria-hidden="true">→</span></a>
        </div>
        {hero && <a className="hero-location" href={'/places/' + hero.id}><span aria-hidden="true">⌖</span> {hero.title}</a>}
      </div>
      {hero && <div className="hero-credit"><PhotoCredit photo={hero.leadPhoto} /></div>}
    </section>
    <section className="shell section" aria-labelledby="browse-title">
      <h2 id="browse-title">Plan your visit</h2>
      <div className="category-grid">
        {categories.map(category => <a href={category.path} key={category.key} className={'category-card ' + category.key}>
          <span className="category-mark" aria-hidden="true">{category.mark}</span>
          <span><strong>{category.title}</strong><small>{category.description}</small></span>
          <span className="category-arrow" aria-hidden="true">→</span>
        </a>)}
      </div>
    </section>
    <section className="shell section featured" aria-labelledby="featured-title">
      <h2 id="featured-title">Featured places</h2>
      <Message state={featured} />
      {featured.value && (firstByCategory.length
        ? <div className="listing-grid">{firstByCategory.map(listing => <ListingCard key={listing.id} listing={listing} />)}</div>
        : <p className="notice">Featured places will appear here when they are published.</p>)}
    </section>
  </>;
}

const blankFilters = { q: '', minPrice: '', maxPrice: '', minRating: '', diet: '', openNow: false, page: 1 };

function initialFilters(category) {
  const query = new URLSearchParams(location.search);
  return {
    q: (query.get('q') ?? '').slice(0, 80),
    minPrice: query.get('minPrice') ?? '',
    maxPrice: query.get('maxPrice') ?? '',
    minRating: query.get('minRating') ?? '',
    diet: category === 'food' ? query.get('diet') ?? '' : '',
    openNow: category === 'food' && query.get('openNow') === 'true',
    page: /^\d{1,5}$/.test(query.get('page') ?? '') ? Number(query.get('page')) : 1,
  };
}

function BrowsePage({ category }) {
  const [filters, setFilters] = useState(() => initialFilters(category.key));
  const key = JSON.stringify(filters);
  const state = useRequest(signal => browse({ category: category.key, ...filters }, signal), key, 220);

  useEffect(() => {
    const query = new URLSearchParams();
    for (const [name, value] of Object.entries(filters)) {
      if (value !== blankFilters[name]) query.set(name, value);
    }
    history.replaceState(null, '', category.path + (query.size ? '?' + query : ''));
  }, [key, category.path]);

  function update(event) {
    const { name, type, value, checked } = event.target;
    setFilters(previous => ({ ...previous, [name]: type === 'checkbox' ? checked : value, page: 1 }));
  }

  const paginated = state.value;
  const pages = paginated ? Math.ceil(paginated.total / paginated.pageSize) : 0;
  return <section className="shell subpage">
    <p className="eyebrow"><a href="/">Home</a> <span aria-hidden="true">/</span> {category.label}</p>
    <h1>{category.title}</h1>
    <p className="intro">{category.description}</p>
    <form className="filter-panel" aria-label="Filter listings" onSubmit={event => event.preventDefault()}>
      <label className="search-field">Search by name<input name="q" type="search" placeholder="Enter a place name" maxLength="80" value={filters.q} onChange={update} /></label>
      <label>Min price (LKR)<input name="minPrice" type="number" min="0" step="1" value={filters.minPrice} onChange={update} /></label>
      <label>Max price (LKR)<input name="maxPrice" type="number" min="0" step="1" value={filters.maxPrice} onChange={update} /></label>
      <label>Minimum rating<select name="minRating" value={filters.minRating} onChange={update}>
        <option value="">Any rating</option>{[1, 2, 3, 4, 5].map(value => <option value={value} key={value}>{value}+</option>)}
      </select></label>
      {category.key === 'food' && <>
        <label>Diet<select name="diet" value={filters.diet} onChange={update}>
          <option value="">Any diet</option><option value="vegetarian">Vegetarian</option>
          <option value="vegan">Vegan</option><option value="halal">Halal</option>
        </select></label>
        <label className="check"><input name="openNow" type="checkbox" checked={filters.openNow} onChange={update} /> Open now in Galle</label>
      </>}
      <button type="button" className="button secondary" onClick={() => setFilters(blankFilters)}>Clear filters</button>
    </form>
    <Message state={state} />
    {paginated && <>
      <p className="results-count" role="status">{paginated.total} {paginated.total === 1 ? 'place' : 'places'} found</p>
      {paginated.items.length
        ? <div className="listing-grid">{paginated.items.map(listing => <ListingCard key={listing.id} listing={listing} />)}</div>
        : <p className="notice">No places on this page. Clear the filters or try a different search.</p>}
      {(pages > 1 || paginated.page > 1) && <nav className="pagination" aria-label="Results pages">
        <button className="button secondary" disabled={filters.page <= 1} onClick={() => setFilters({ ...filters, page: filters.page - 1 })}>Previous</button>
        <span>Page {filters.page} of {Math.max(1, pages)}</span>
        <button className="button secondary" disabled={filters.page >= pages} onClick={() => setFilters({ ...filters, page: filters.page + 1 })}>Next</button>
      </nav>}
    </>}
  </section>;
}

function Unavailable({ children }) {
  return <section className="shell subpage"><h1>Place unavailable</h1>
    <p>{children}</p><a className="button secondary" href="/">Back to home</a>
  </section>;
}

function DetailPage({ id }) {
  const state = useRequest(signal => request('/listings/' + id, { signal }), id);
  if (state.error?.status === 404) return <Unavailable>This listing may have been removed or hidden.</Unavailable>;
  if (!state.value) return <section className="shell subpage"><Message state={state} loading="Loading this place…" /></section>;
  const detail = state.value;
  const { listing } = detail;
  const category = categories.find(item => item.key === listing.category);
  const hours = detail.opensAtMinute != null && detail.closesAtMinute != null
    ? formatMinute(detail.opensAtMinute) + ' – ' + formatMinute(detail.closesAtMinute) + ' (Galle time)' : null;
  const facts = [
    ['Price', price(listing)],
    ['Rating', listing.rating == null ? 'Unrated' : listing.rating.toFixed(1) + ' / 5'],
    ['Hotel stars', detail.hotelStars], ['Facilities', detail.facilities],
    ['Entry fee', detail.entryFee === null ? null : detail.entryFee === 0 ? 'Free' : money.format(detail.entryFee)],
    ['Opening hours', hours], ['Cuisine', detail.cuisine], ['Menu highlights', detail.menuHighlights],
    ['Dietary options', detail.dietTags?.split(',').map(tag => tag.trim()).join(', ')],
  ].filter(([, value]) => value != null && value !== '');
  return <article className="shell subpage detail">
    <p className="eyebrow"><a href="/">Home</a> <span aria-hidden="true">/</span> <a href={category?.path}>{category?.label}</a></p>
    <h1>{listing.title}</h1>
    <p className="intro">{listing.address}</p>
    <div className="detail-grid">
      <div>
        {detail.photos.length > 0 && <section className="gallery" aria-label="Photo gallery">
          {detail.photos.map(photo => <figure key={photo.url}>
            <Photo photo={photo} eager={photo === detail.photos[0]} />
            <figcaption><PhotoCredit photo={photo} /></figcaption>
          </figure>)}
        </section>}
        <section><h2>About this place</h2><p>{detail.description}</p></section>
      </div>
      <aside className="facts">
        <h2>Visit information</h2>
        <dl>{facts.map(([label, value]) => <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>
        {detail.phone && <p><a href={'tel:' + detail.phone.replace(/[^\d+]/g, '')}>{detail.phone}</a></p>}
        {detail.email && <p><a href={'mailto:' + encodeURIComponent(detail.email)}>{detail.email}</a></p>}
      </aside>
    </div>
    <MapView detail={detail} />
    <section className="section reviews">
      <h2>Visitor reviews</h2>
      {detail.reviews.length === 0
        ? <p>No published reviews yet.</p>
        : detail.reviews.map((review, index) => <article key={review.createdAtUtc + '-' + index}>
          <h3>{review.author} · {review.rating} / 5 <time dateTime={review.createdAtUtc}>{date.format(new Date(review.createdAtUtc))}</time></h3>
          <p>{review.comment}</p>
        </article>)}
    </section>
  </article>;
}

function formatMinute(minute) {
  return [Math.floor(minute / 60), minute % 60].map(value => String(value).padStart(2, '0')).join(':');
}

function MapView({ detail }) {
  const { latitude, longitude, listing } = detail;
  const position = latitude + ',' + longitude;
  const bounds = [Math.max(-180, longitude - 0.006), Math.max(-90, latitude - 0.004),
    Math.min(180, longitude + 0.006), Math.min(90, latitude + 0.004)].join(',');
  const embed = new URL('https://www.openstreetmap.org/export/embed.html');
  embed.search = new URLSearchParams({ bbox: bounds, layer: 'mapnik', marker: position });
  const link = 'https://www.openstreetmap.org/?mlat=' + latitude + '&mlon=' + longitude
    + '#map=16/' + latitude + '/' + longitude;
  return <section className="section">
    <h2>Location</h2>
    <p>{listing.address} · <a href={link} target="_blank" rel="noreferrer">Open in OpenStreetMap</a></p>
    <iframe className="map" src={embed.href} title={'Map showing ' + listing.title} loading="lazy" />
  </section>;
}

// Draws the QR code as SVG squares, so no generated HTML is inserted into the page. Error correction
// level Q still scans with about a quarter of the code scuffed or dirty, which suits an outdoor sign.
function QrCode({ text }) {
  const { size, path } = useMemo(() => {
    const code = qrcode(0, 'Q');
    code.addData(text);
    code.make();
    const count = code.getModuleCount();
    const quietZone = 4; // white border the QR standard requires around the code
    let modules = '';
    for (let row = 0; row < count; row++) {
      for (let column = 0; column < count; column++) {
        if (code.isDark(row, column)) modules += 'M' + (column + quietZone) + ' ' + (row + quietZone) + 'h1v1h-1z';
      }
    }
    return { size: count + quietZone * 2, path: modules };
  }, [text]);
  return <svg className="qr-code" viewBox={'0 0 ' + size + ' ' + size} role="img" shapeRendering="crispEdges"
    aria-label={'QR code that opens ' + text}>
    <rect width={size} height={size} fill="#fff" />
    <path d={path} fill="#000" />
  </svg>;
}

// The address a phone must use to reach this site. "localhost" works only on this computer.
function siteOrigin(value) {
  try {
    const url = new URL(value.trim());
    return /^https?:$/.test(url.protocol) && url.hostname ? url.origin : null;
  } catch {
    return null;
  }
}

const onlyThisComputer = /^(localhost|127(\.\d{1,3}){3}|\[::1\])$/;

function SignPage({ id }) {
  const state = useRequest(signal => request('/listings/' + id, { signal }), id);
  const [address, setAddress] = useState(location.origin);
  const origin = siteOrigin(address);
  const local = origin && onlyThisComputer.test(new URL(origin).hostname);
  if (state.error?.status === 404) return <Unavailable>QR signs can be made only for published places.</Unavailable>;
  if (!state.value) return <section className="shell subpage"><Message state={state} loading="Loading this place…" /></section>;
  const { listing } = state.value;
  const category = categories.find(item => item.key === listing.category);
  const url = origin + '/places/' + listing.id;
  const hint = !origin ? 'address-error' : local ? 'address-warning' : undefined;
  return <section className="shell subpage sign-page">
    <div className="sign-tools">
      <p className="eyebrow"><a href="/">Home</a> <span aria-hidden="true">/</span> <a href={'/places/' + listing.id}>{listing.title}</a></p>
      <h1>QR sign</h1>
      <p className="intro">Print this sign for the place. Visitors scan it to open the place’s page on their phone.</p>
      <label>Website address in the code
        <input value={address} onChange={event => setAddress(event.target.value)} maxLength="200"
          inputMode="url" spellCheck="false" aria-invalid={!origin} aria-describedby={hint} />
      </label>
      {!origin && <p className="field-error" id="address-error">Enter a full address, for example http://192.168.1.20:5000.</p>}
      {local && <p className="notice warning" id="address-warning">Phones cannot open <strong>{new URL(origin).hostname}</strong>:
        it only works on this computer. Enter this computer’s network address (<code>ipconfig</code>, “IPv4 Address”)
        with the port, for example http://192.168.1.20:5000, or open this page from that address.</p>}
      <button type="button" className="button primary" disabled={!origin} onClick={() => print()}>Print sign</button>
    </div>
    {origin && <div className={'sign ' + listing.category}>
      <p className="sign-brand"><span className="brand-mark" aria-hidden="true">G</span> Galle Fort Tourism</p>
      <p className="sign-category">{category?.label}</p>
      <h2>{listing.title}</h2>
      <QrCode text={url} />
      <p className="sign-call">Scan for opening hours, the map and visitor reviews</p>
      <p className="sign-url">{url}</p>
    </div>}
  </section>;
}

function Contact() {
  const [fields, setFields] = useState({});
  const [status, setStatus] = useState({});
  async function submit(event) {
    event.preventDefault();
    const form = event.currentTarget;
    const input = Object.fromEntries(new FormData(form));
    setFields({});
    setStatus({ busy: true });
    try {
      await sendEnquiry(input);
      form.reset();
      setStatus({ message: 'Your enquiry was received.' });
    } catch (error) {
      setFields(error.fields ?? {});
      setStatus({ message: error.status === 400 ? 'Check the highlighted fields and try again.' : error.message, error: true });
    }
  }
  const input = [
    ['name', 'Name', 'text', 120, 'name'],
    ['email', 'Email', 'email', 254, 'email'],
    ['message', 'Message', 'textarea', 2000],
  ];
  return <section className="shell subpage contact-page">
    <p className="eyebrow"><a href="/">Home</a> <span aria-hidden="true">/</span> Contact</p>
    <h1>Contact the Tourism Board</h1>
    <p className="intro">Send an enquiry about visiting Galle Fort.</p>
    <form className="contact-form" onSubmit={submit}>
      <fieldset disabled={status.busy}>
        {input.map(([name, label, type, maxLength, autoComplete]) => {
          const props = { name, maxLength, required: true, 'aria-invalid': !!fields[name], 'aria-describedby': fields[name] ? name + '-error' : undefined };
          return <label key={name}>{label}
            {type === 'textarea' ? <textarea {...props} rows="6" /> : <input {...props} type={type} autoComplete={autoComplete} />}
            {fields[name] && <span className="field-error" id={name + '-error'}>{fields[name].join(' ')}</span>}
          </label>;
        })}
        <button className="button primary" type="submit">{status.busy ? 'Sending…' : 'Send enquiry'}</button>
      </fieldset>
      <p role="status" className={status.error ? 'field-error' : 'form-status'}>{status.message}</p>
    </form>
  </section>;
}

function App() {
  const path = location.pathname.replace(/\/+$/, '') || '/';
  const category = categories.find(item => item.path === path);
  const [, id, sign] = /^\/places\/(\d+)(\/sign)?$/.exec(path) ?? [];
  const title = category?.title ?? (path === '/contact' ? 'Contact' : sign ? 'QR sign' : id ? 'Place details' : '');
  useEffect(() => { document.title = title ? title + ' | Galle Fort Tourism' : 'Galle Fort Tourism'; }, [title]);
  return <>
    <a className="skip-link" href="#main">Skip to content</a>
    <Header path={path} />
    <main id="main">
      {category ? <BrowsePage category={category} /> : sign ? <SignPage id={id} /> : id ? <DetailPage id={id} /> : path === '/contact'
        ? <Contact /> : path === '/' ? <Home /> : <section className="shell subpage"><h1>Page unavailable</h1><a href="/">Back to home</a></section>}
    </main>
    <footer className="site-footer"><div className="shell">
      <a className="brand" href="/"><span className="brand-mark" aria-hidden="true">G</span><span>Galle Fort</span></a>
      <a href="/contact">Tourism Board enquiries</a>
    </div></footer>
  </>;
}

createRoot(document.getElementById('app')).render(<App />);
