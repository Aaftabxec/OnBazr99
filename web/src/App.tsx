import { useEffect, useRef, useState, type CSSProperties } from 'react'
import { BrowserRouter, Link, Route, Routes, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { AuthProvider, useAuth } from './auth'
import { api, type Category } from './api'
import { Icon } from './pages/Art'
import Home from './pages/Home'
import Login from './pages/Login'
import Dashboard from './pages/Dashboard'
import AddBusiness from './pages/AddBusiness'
import RequestForm from './pages/RequestForm'
import Staff from './pages/Staff'
import ManageSite from './pages/ManageSite'
import { Privacy, Terms } from './pages/Legal'
import WorkspaceLayout from './Workspace'

// The strip follows the wireframe's order; the original launch categories follow after it.
const CAT_ORDER: [string, string][] = [
  ['fashion', 'Fashion and clothing'], ['mobiles', 'Mobiles'], ['electronics', 'Electronics'], ['beauty', 'Beauty'],
  ['home', 'Home'], ['appliances', 'Appliances'], ['toys', 'Toys, baby and kids'], ['food', 'Food and restaurants'],
  ['auto', 'Auto accessories'], ['sports', 'Sports and fitness'], ['furniture', 'Furniture'], ['music', 'Music'],
  ['two-wheelers', '2 Wheelers'], ['islamic-gifts', 'Religious and gifts'], ['perfume', 'Perfume and fragrance'], ['services', 'Services'],
]
const SHORT_NAME: Record<string, string> = { fashion: 'Fashion' }   // the strip shows this; the full name stays on hover
const CAT_COLOURS: Record<string, string> = {
  '': '#0b6b5c', perfume: '#b0306e', 'islamic-gifts': '#0f7a5a', fashion: '#5b47c2', food: '#d0561b', services: '#1f6fb2',
}

const AREA_KEY = 'onbazr.area'
const POPULAR_AREAS = ['Camp', 'Tilakwadi', 'Shahapur', 'Khanapur Road', 'Angol', 'Sadashiv Nagar']

type Place = { name: string; detail: string }

/**
 * Looks up places anywhere in India (OpenStreetMap data, through the free Photon search service).
 * Only the text the shopper types is sent; nothing else about them is.
 */
/** Turns the device's position into a place name. The position is used once and is not kept. */
async function placeAt(lat: number, lon: number, signal: AbortSignal): Promise<string> {
  const res = await fetch(`https://photon.komoot.io/reverse?lang=en&lat=${lat}&lon=${lon}`, { signal })
  if (!res.ok) throw new Error('lookup failed')
  const data = await res.json() as { features?: { properties: Record<string, string> }[] }
  const p = data.features?.[0]?.properties
  if (!p || (p.countrycode && p.countrycode !== 'IN')) throw new Error('outside')
  const name = p.locality ?? p.suburb ?? p.district ?? p.city ?? p.county ?? p.name
  if (!name) throw new Error('no name')
  return name
}

async function searchIndia(text: string, signal: AbortSignal): Promise<Place[]> {
  const url = 'https://photon.komoot.io/api/?limit=10&lang=en&osm_tag=place&bbox=68.0,6.5,97.5,35.8&q=' + encodeURIComponent(text)
  const res = await fetch(url, { signal })
  if (!res.ok) throw new Error('place search failed')
  const data = await res.json() as { features?: { properties: Record<string, string> }[] }
  const seen = new Set<string>()
  const out: Place[] = []
  for (const { properties: p } of data.features ?? []) {
    if (p.countrycode !== 'IN' || !p.name) continue
    const detail = [p.district ?? p.county, p.state].filter((x, i, a) => x && a.indexOf(x) === i && x !== p.name).join(', ')
    const key = (p.name + '|' + detail).toLowerCase()
    if (!seen.has(key)) { seen.add(key); out.push({ name: p.name, detail }) }
  }
  return out
}

/** The place the shopper is in. They type it themselves; it narrows the directory to that area. */
function LocationPicker({ area, onChange }: { area: string; onChange: (a: string) => void }) {
  const [open, setOpen] = useState(false)
  const [text, setText] = useState(area)
  const box = useRef<HTMLDivElement>(null)
  const [known, setKnown] = useState<string[]>(POPULAR_AREAS)
  useEffect(() => { setText(area) }, [area])
  useEffect(() => {   // areas that really have shops, so the suggestions are never empty places
    if (!open) return
    api.search({ pageSize: '50' }).then(r => {
      const seen = new Map<string, string>()
      for (const b of r.items) { const a = b.area.trim(); if (a && !seen.has(a.toLowerCase())) seen.set(a.toLowerCase(), a) }
      if (seen.size) setKnown([...seen.values()].sort((x, y) => x.localeCompare(y)))
    }).catch(() => {})
  }, [open])
  const [locating, setLocating] = useState(false)
  const [locError, setLocError] = useState('')
  function useMyLocation() {
    setLocError('')
    if (!navigator.geolocation) { setLocError('Your browser cannot find your location. Please type it instead.'); return }
    setLocating(true)
    navigator.geolocation.getCurrentPosition(
      async pos => {
        try { apply(await placeAt(pos.coords.latitude, pos.coords.longitude, new AbortController().signal)) }
        catch (e) { setLocError((e as Error).message === 'outside' ? 'You seem to be outside India. Please type a place instead.' : 'Could not turn your position into a place name. Please type it instead.') }
        finally { setLocating(false) }
      },
      err => { setLocating(false); setLocError(err.code === err.PERMISSION_DENIED ? 'Location is blocked. Allow it for this site in your browser, or type a place.' : 'Could not get your location. Please type a place instead.') },
      { enableHighAccuracy: false, timeout: 10000, maximumAge: 300000 })
  }
  const typed = text.trim()
  const [india, setIndia] = useState<Place[]>([])
  const [looking, setLooking] = useState(false)
  const [offline, setOffline] = useState(false)
  useEffect(() => {   // search all of India while the shopper types
    if (!open || typed.length < 2) { setIndia([]); setLooking(false); return }
    const ctl = new AbortController()
    setLooking(true)
    const t = setTimeout(() => {
      searchIndia(typed, ctl.signal).then(p => { setIndia(p); setOffline(false) })
        .catch(e => { if ((e as Error).name !== 'AbortError') { setIndia([]); setOffline(true) } })
        .finally(() => { if (!ctl.signal.aborted) setLooking(false) })
    }, 350)
    return () => { clearTimeout(t); ctl.abort() }
  }, [typed, open])
  const matches = known.filter(a => !typed || a.toLowerCase().includes(typed.toLowerCase()))
  const exact = known.some(a => a.toLowerCase() === typed.toLowerCase())
  useEffect(() => {
    if (!open) return
    const away = (e: MouseEvent) => { if (box.current && !box.current.contains(e.target as Node)) setOpen(false) }
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('mousedown', away); document.addEventListener('keydown', esc)
    return () => { document.removeEventListener('mousedown', away); document.removeEventListener('keydown', esc) }
  }, [open])
  const apply = (a: string) => { onChange(a.trim().slice(0, 60)); setOpen(false) }
  return (
    <div className="loc" ref={box}>
      <button type="button" className="pill" aria-haspopup="dialog" aria-expanded={open} onClick={() => setOpen(o => !o)}>
        <Icon name="pin" size={18} />{area || 'Belagavi'}
      </button>
      {open && (
        <form className="loc-pop" role="dialog" aria-label="Choose your area" onSubmit={e => { e.preventDefault(); apply(text) }}>
          <label>Search any place in India
            <input autoFocus maxLength={60} placeholder="Type an area, city or town" value={text} onChange={e => setText(e.target.value)} />
          </label>
          <button type="button" className="loc-here" disabled={locating} onClick={useMyLocation}>
            <Icon name="pin" size={16} />{locating ? 'Finding your location...' : 'Use my current location'}
          </button>
          {locError && <p className="error" role="alert">{locError}</p>}
          <ul className="loc-list" aria-label="Places">
            {typed && !exact && <li><button type="button" className="add" onClick={() => apply(typed)}>Use &ldquo;{typed}&rdquo; as my location</button></li>}
            {matches.length > 0 && <li className="loc-head">Areas with shops on OnBazr</li>}
            {matches.map(a => <li key={a}><button type="button" className={a.toLowerCase() === area.toLowerCase() ? 'on' : ''} onClick={() => apply(a)}><Icon name="pin" size={14} />{a}</button></li>)}
            {typed.length >= 2 && <li className="loc-head">Places in India{looking ? ' (searching...)' : ''}</li>}
            {india.map(p => <li key={p.name + p.detail}><button type="button" onClick={() => apply(p.name)}><Icon name="pin" size={14} /><span>{p.name}{p.detail && <small className="muted"> {p.detail}</small>}</span></button></li>)}
            {typed.length >= 2 && !looking && india.length === 0 && <li className="muted">{offline ? 'Place search is not reachable right now. You can still use what you typed.' : 'No place found. You can still use what you typed.'}</li>}
          </ul>
          <div className="loc-actions">
            <button className="btn" disabled={!typed}>Set location</button>
            {area && <button type="button" className="btn secondary" onClick={() => apply('')}>Show all of Belagavi</button>}
          </div>
        </form>
      )}
    </div>
  )
}

function Header() {
  const { session, signOut } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const [params] = useSearchParams()
  const [cats, setCats] = useState<Category[]>([])
  useEffect(() => { api.categories().then(setCats).catch(() => {}) }, [])
  useEffect(() => {   // bring back the area chosen on an earlier visit
    if (pathname !== '/' || params.has('area')) return
    let saved = ''
    try { saved = localStorage.getItem(AREA_KEY) ?? '' } catch { /* private mode */ }
    if (saved) { const p = new URLSearchParams(params); p.set('area', saved); navigate('/?' + p.toString(), { replace: true }) }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  const strip = useRef<HTMLElement>(null)
  useEffect(() => {   // keep the chosen category in view when the strip is wider than the screen
    const bar = strip.current
    const on = bar?.querySelector<HTMLElement>('[aria-current=page]')
    if (bar && on) bar.scrollTo({ left: on.offsetLeft - (bar.clientWidth - on.offsetWidth) / 2, behavior: 'smooth' })
  }, [pathname, params, cats])

  const ordered = CAT_ORDER.map(([slug, name]) => cats.find(c => c.slug === slug) ?? { id: slug, slug, name })
    .concat(cats.filter(c => !CAT_ORDER.some(([s]) => s === c.slug)))
  const q = params.get('q') ?? ''
  const category = params.get('category') ?? ''
  const area = params.get('area') ?? ''
  const href = (next: { q?: string; category?: string; area?: string }) => {
    const p = new URLSearchParams()
    const nq = next.q ?? q, nc = next.category ?? category, na = next.area ?? area
    if (nq) p.set('q', nq)
    if (nc) p.set('category', nc)
    if (na) p.set('area', na)
    const s = p.toString()
    return s ? `/?${s}` : '/'
  }

  return (
    <header className="top">
      <div className="top-row">
        <Link to="/" className="brand"><img src="/favicon.svg" alt="" />OnBazr</Link>
        <div className="search top-search">
          <input placeholder="Search perfumes, attar, tailors, biryani..." value={q} aria-label="Search businesses"
            onChange={e => navigate(href({ q: e.target.value }), { replace: pathname === '/' })} />
          <Icon name="search" />
        </div>
        <nav className="top-actions">
          {session ? (<><Link to="/admin" className="pill">Dashboard</Link><button className="pill" onClick={signOut}>Sign out</button></>)
                   : <Link to="/login" className="pill"><Icon name="user" size={18} />Login / Sign in</Link>}
          <LocationPicker area={area} onChange={a => {
            try { if (a) localStorage.setItem(AREA_KEY, a); else localStorage.removeItem(AREA_KEY) } catch { /* private mode */ }
            navigate(href({ area: a }))
          }} />
        </nav>
      </div>
      <nav className="catnav" aria-label="Category" ref={strip}>
        {[{ slug: '', name: 'All' }, ...ordered].map(c => (
          <Link key={c.slug} to={href({ category: c.slug })} title={c.name} style={{ '--c': CAT_COLOURS[c.slug] ?? CAT_COLOURS[''] } as CSSProperties}
            aria-current={pathname === '/' && category === c.slug ? 'page' : undefined}>
            <span><Icon name={c.slug || 'all'} size={28} /></span><b>{SHORT_NAME[c.slug] ?? c.name}</b>
          </Link>
        ))}
      </nav>
    </header>
  )
}

function AppRoutes() {
  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/login" element={<Login />} />
      <Route path="/admin" element={<Dashboard />} />
      <Route path="/admin/new" element={<AddBusiness />} />
      <Route path="/admin/request" element={<RequestForm />} />
      <Route path="/admin/staff" element={<Staff />} />
      <Route path="/manage/:id" element={<ManageSite />} />
      <Route path="/privacy" element={<Privacy />} />
      <Route path="/terms" element={<Terms />} />
      <Route path="*" element={<p>Page not found.</p>} />
    </Routes>
  )
}

function Shell() {
  const { pathname } = useLocation()
  const { session } = useAuth()
  const bare = pathname === '/login'   // sign in and sign up show only their own form
  // Three layouts: shoppers (header, categories, footer), OnBazr admin and managers, and business owners.
  // The last two share one signed-in layout (WorkspaceLayout) that looks different for each role.
  const workspace = !!session && (pathname.startsWith('/admin') || pathname.startsWith('/manage'))
  const [footCats, setFootCats] = useState<Category[]>([])
  useEffect(() => { api.categories().then(setFootCats).catch(() => {}) }, [])
  if (workspace) return <WorkspaceLayout><AppRoutes /></WorkspaceLayout>
  return (
    <>
        {!bare && <Header />}
        <main>
          <AppRoutes />
        </main>
        {!bare && <footer className="foot">
          <div className="foot-grid">
            <div className="foot-info">
              <Link to="/" className="brand"><img src="/favicon.svg" alt="" />OnBazr</Link>
              <p>OnBazr, local businesses in Belagavi</p>
              <div className="socials">
                {['', ...footCats.map(c => c.slug)].slice(0, 5).map(s => (
                  <Link key={s} to={s ? `/?category=${s}` : '/'} aria-label={footCats.find(c => c.slug === s)?.name ?? 'All'}><Icon name={s || 'all'} size={18} /></Link>
                ))}
              </div>
            </div>
            <ul className="foot-links">
              <li><Link to="/">Home</Link></li>
              <li><Link to="/admin/request">List my business</Link></li>
              <li><Link to="/privacy">Privacy policy</Link></li>
              <li><Link to="/terms">Terms of use</Link></li>
            </ul>
            <ul className="foot-links">
              {footCats.map(c => <li key={c.slug}><Link to={`/?category=${c.slug}`}>{c.name}</Link></li>)}
            </ul>
          </div>
        </footer>}
    </>
  )
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Shell />
      </BrowserRouter>
    </AuthProvider>
  )
}
