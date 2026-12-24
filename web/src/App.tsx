import { useEffect, useState, type CSSProperties } from 'react'
import { BrowserRouter, Link, Route, Routes, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { AuthProvider, useAuth } from './auth'
import { api, type Category } from './api'
import { Icon } from './pages/Art'
import SearchBox from './pages/SearchBox'
import Home from './pages/Home'
import Login from './pages/Login'
import Dashboard from './pages/Dashboard'
import AddBusiness from './pages/AddBusiness'
import RequestForm from './pages/RequestForm'
import Staff from './pages/Staff'
import ManageSite from './pages/ManageSite'

const CAT_ORDER: [string, string][] = [
  ['fashion', 'Fashion and clothing'], ['food', 'Food and restaurants'], ['islamic-gifts', 'Islamic and gifts'],
  ['perfume', 'Perfume and fragrance'], ['services', 'Services'],
]
const CAT_COLOURS: Record<string, string> = {
  '': '#0b6b5c', perfume: '#b0306e', 'islamic-gifts': '#0f7a5a', fashion: '#5b47c2', food: '#d0561b', services: '#1f6fb2',
}

function Header() {
  const { session, signOut } = useAuth()
  const navigate = useNavigate()
  const { pathname } = useLocation()
  const [params] = useSearchParams()
  const [cats, setCats] = useState<Category[]>([])
  useEffect(() => { api.categories().then(setCats).catch(() => {}) }, [])

  const ordered = CAT_ORDER.map(([slug, name]) => cats.find(c => c.slug === slug) ?? { id: slug, slug, name })
    .concat(cats.filter(c => !CAT_ORDER.some(([s]) => s === c.slug)))
  const q = params.get('q') ?? ''
  const category = params.get('category') ?? ''
  const href = (next: { q?: string; category?: string }) => {
    const p = new URLSearchParams()
    const nq = next.q ?? q, nc = next.category ?? category
    if (nq) p.set('q', nq)
    if (nc) p.set('category', nc)
    const s = p.toString()
    return s ? `/?${s}` : '/'
  }

  return (
    <header className="top">
      <div className="top-row">
        <Link to="/" className="brand"><img src="/favicon.svg" alt="" />OnBazr</Link>
        <SearchBox value={q} categories={ordered}
          // Only the home page filters as you type; elsewhere you stay put until you pick a suggestion or press Enter.
          onType={text => { if (pathname === '/') navigate(href({ q: text }), { replace: true }) }}
          onSearch={text => navigate(href({ q: text, category: '' }), { replace: pathname === '/' })}
          onCategory={slug => navigate(href({ q: '', category: slug }))} />
        <nav className="top-actions">
          {session ? (<><Link to="/admin" className="pill">Dashboard</Link><button className="pill" onClick={signOut}>Sign out</button></>)
                   : <Link to="/login" className="pill"><Icon name="user" size={18} />Login / Sign in</Link>}
          <span className="pill static"><Icon name="pin" size={18} />Belagavi</span>
        </nav>
      </div>
      <nav className="catnav" aria-label="Category">
        {[{ slug: '', name: 'All' }, ...ordered].map(c => (
          <Link key={c.slug} to={href({ category: c.slug })} style={{ '--c': CAT_COLOURS[c.slug] ?? CAT_COLOURS[''] } as CSSProperties}
            aria-current={pathname === '/' && category === c.slug ? 'page' : undefined}>
            <span><Icon name={c.slug || 'all'} size={28} /></span>{c.name}
          </Link>
        ))}
      </nav>
    </header>
  )
}

export default function App() {
  const [footCats, setFootCats] = useState<Category[]>([])
  useEffect(() => { api.categories().then(setFootCats).catch(() => {}) }, [])
  return (
    <AuthProvider>
      <BrowserRouter>
        <Header />
        <main>
          <Routes>
            <Route path="/" element={<Home />} />
            <Route path="/login" element={<Login />} />
            <Route path="/admin" element={<Dashboard />} />
            <Route path="/admin/new" element={<AddBusiness />} />
            <Route path="/admin/request" element={<RequestForm />} />
            <Route path="/admin/staff" element={<Staff />} />
            <Route path="/manage/:id" element={<ManageSite />} />
            <Route path="*" element={<p>Page not found.</p>} />
          </Routes>
        </main>
        <footer className="foot">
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
            </ul>
            <ul className="foot-links">
              {footCats.map(c => <li key={c.slug}><Link to={`/?category=${c.slug}`}>{c.name}</Link></li>)}
            </ul>
          </div>
        </footer>
      </BrowserRouter>
    </AuthProvider>
  )
}
