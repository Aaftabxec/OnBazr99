import { useEffect, useState, type CSSProperties } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api, type Business, type Category, type Deal, type Paged } from '../api'
import { Icon, Street } from './Art'

// Each category keeps its own colour across the tiles and cards.
const COLOURS: Record<string, string> = {
  '': '#0b6b5c', perfume: '#b0306e', 'islamic-gifts': '#0f7a5a', fashion: '#5b47c2', food: '#d0561b', services: '#1f6fb2',
}
const HERO_TINTS = ['#0e7c69', '#b0306e', '#5b47c2', '#d0561b']
const colour =(slug: string) => ({ '--c': COLOURS[slug] ?? COLOURS[''] }) as CSSProperties

function BusinessCard({ b, cats }: { b: Business; cats: Category[] }) {
  return (
    <li className="card" style={colour(b.categorySlug)}>
      <div className="card-art" aria-hidden="true">
        <Icon name={b.categorySlug} size={96} />
        <span>{b.name.trim().charAt(0).toUpperCase()}</span>
      </div>
      <div className="card-body">
        <p className="tag">{b.categorySlug === 'fashion' && <i className="fa-solid fa-shirt" aria-hidden="true" style={{ marginRight: 6 }}></i>}{cats.find(c => c.slug === b.categorySlug)?.name ?? b.categorySlug}</p>
        <h3>{b.name}</h3>
        <p className="muted where"><Icon name="pin" size={16} />{b.area}</p>
        {b.tagline && <p>{b.tagline}</p>}
        {b.priceFrom != null && <p className="price">From ₹{b.priceFrom}{b.priceTo != null ? ` to ₹${b.priceTo}` : ''}</p>}
        <p className="pay">{b.paymentOptions.map(p => <span className="chip" key={p}>{p}</span>)}</p>
        {b.url && <a className="btn" href={b.url} target="_blank" rel="noopener noreferrer">Visit website &rarr;</a>}
      </div>
    </li>
  )
}

export default function Home() {
  const [cats, setCats] = useState<Category[]>([])
  const [params] = useSearchParams()
  const q = params.get('q') ?? ''
  const category = params.get('category') ?? ''
  const area = params.get('area') ?? ''
  const [result, setResult] = useState<Paged<Business> | null>(null)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  useEffect(() => { api.categories().then(setCats).catch(() => {}) }, [])

  useEffect(() => {
    const t = setTimeout(() => {
      setLoading(true)
      api.search({ q, category, area })
        .then(r => { setResult(r); setError('') })
        .catch(e => setError(e.message))
        .finally(() => setLoading(false))
    }, 250)
    return () => clearTimeout(t)
  }, [q, category, area])

  const [slide, setSlide] = useState(0)
  useEffect(() => {
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) return
    const t = setInterval(() => setSlide(s => (s + 1) % HERO_TINTS.length), 5000)
    return () => clearInterval(t)
  }, [])

  // Deals and offers are set by an admin; the section only shows when there is at least one.
  const [deals, setDeals] = useState<Deal[]>([])
  useEffect(() => { api.deals().then(d => setDeals(d.items)).catch(() => {}) }, [])

  return (
    <>
      {deals.length > 0 && (
        <section aria-label="Deals / Offers">
          <h2 className="section-title first"><span>Deals / Offers</span></h2>
          <ul className="grid deals-grid">
            {deals.map((d, i) => (
              <li key={i} className="card deal">
                {d.imageUrl
                  ? /\.(mp4|webm)$/i.test(d.imageUrl)
                    ? <video className="deal-img" src={d.imageUrl} autoPlay muted loop playsInline />
                    : <img className="deal-img" src={d.imageUrl} alt="" loading="lazy" />
                  : null}
                <div className="card-body">
                  <h3>{d.title}</h3>
                  {d.text && <p>{d.text}</p>}
                  {d.link && <a className="btn" href={d.link} {...(/^https?:/.test(d.link) ? { target: '_blank', rel: 'noopener noreferrer' } : {})}>{d.buttonText || 'View'} &rarr;</a>}
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}

      <section className="hero" style={{ '--h': HERO_TINTS[slide] } as CSSProperties}>
        <div>
          <h1>Find local businesses in <em>Belagavi</em></h1>
          <Link className="btn hero-btn" to="/admin/request">List my business &rarr;</Link>
        </div>
        <Street />
        <div className="dots">
          {HERO_TINTS.map((_, i) => (
            <button key={i} type="button" aria-label={`Slide ${i + 1}`} aria-current={i === slide} onClick={() => setSlide(i)} />
          ))}
        </div>
      </section>

      {error && <p className="error" role="alert">{error}</p>}
      <h2 className="section-title"><span>Explore Businesses</span></h2>
      <p className="muted results" role="status">
        {cats.find(c => c.slug === category)?.name}{area ? ` in ${area}` : ''}{' '}
        {loading ? 'Searching...' : result ? `${result.total} business${result.total === 1 ? '' : 'es'} found` : ''}
      </p>

      <ul className="grid">
        {result?.items.map(b => <BusinessCard key={b.id} b={b} cats={cats} />)}
      </ul>
      {result && result.items.length === 0 && !loading && <p className="empty">
        {area ? `No businesses listed in ${area} yet. ` : 'No businesses match your search yet.'}
        {area && <Link to={`/?${new URLSearchParams({ ...(q && { q }), ...(category && { category }), area: '' }).toString().replace(/&?area=$/, '')}`}
          onClick={() => { try { localStorage.removeItem('onbazr.area') } catch { /* private mode */ } }}>Show all of Belagavi</Link>}
      </p>}

      <aside className="owner">
        <div><h2>Own a shop listed here?</h2><p>Sign in to update your listing and website.</p></div>
        <Link className="btn" to="/admin/request">List my business</Link>
      </aside>
    </>
  )
}
