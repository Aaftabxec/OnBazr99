import { useEffect, useState, type CSSProperties } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { api, type Business, type Category, type Deal, type Paged } from '../api'
import { Street } from './Art'

const HERO_TINTS = ['#0e7c69', '#b0306e', '#5b47c2', '#d0561b']

function BusinessCard({ b, cats }: { b: Business; cats: Category[] }) {
  const cat = cats.find(c => c.slug === b.categorySlug)?.name ?? b.categorySlug
  return (
    <li className="biz">
      <h3>{b.name}</h3>
      <p className="muted">{cat} &middot; {b.area}</p>
      {b.tagline && <p>{b.tagline}</p>}
      {b.priceFrom != null && <p className="muted">From Rs {b.priceFrom}{b.priceTo != null ? ` to Rs ${b.priceTo}` : ''}</p>}
      <p className="pay">{b.paymentOptions.map(p => <span className="chip" key={p}>{p}</span>)}</p>
      {b.url && <a className="btn" href={b.url} target="_blank" rel="noopener noreferrer">Visit website</a>}
    </li>
  )
}

/** One tile in the strip under the categories: a business's own offers, or an admin deal picture. */
function AdTile({ b, d }: { b?: Business; d?: Deal }) {
  const ext = (u: string) => (/^https?:/.test(u) ? { target: '_blank', rel: 'noopener noreferrer' } : {})
  if (b) {
    const inner = <><strong>{b.name}</strong> Ad and Offers</>
    return b.url
      ? <a className="ad ad-biz" href={b.url} target="_blank" rel="noopener noreferrer">{inner}</a>
      : <div className="ad ad-biz">{inner}</div>
  }
  if (!d) return null
  const media = d.imageUrl
    ? /\.(mp4|webm)$/i.test(d.imageUrl)
      ? <video src={d.imageUrl} autoPlay muted loop playsInline aria-label={d.title} />
      : <img src={d.imageUrl} alt={d.title} loading="lazy" />
    : <span className="ad-text">{d.title}</span>
  return d.link
    ? <a className="ad ad-deal" href={d.link} {...ext(d.link)}>{media}</a>
    : <div className="ad ad-deal">{media}</div>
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

  // The first two live businesses get a tile in the ad strip.
  const [adBiz, setAdBiz] = useState<Business[]>([])
  useEffect(() => { api.search({ area, pageSize: '2' }).then(r => setAdBiz(r.items)).catch(() => {}) }, [area])

  // With no search and no category chosen (the All tab) the page shows the ads, the hero and every business listed on OnBazr.
  const rowsMode = !q && !category

  // The list shows a page at a time, with a button for the next page.
  const [loadingMore, setLoadingMore] = useState(false)
  function showMore() {
    if (!result) return
    setLoadingMore(true)
    api.search({ q, category, area, page: String(result.page + 1) })
      .then(r => setResult({ ...r, items: [...result.items, ...r.items] }))
      .catch(e => setError(e.message))
      .finally(() => setLoadingMore(false))
  }
  useEffect(() => { window.scrollTo(0, 0) }, [category, q])

  return (
    <>
      {rowsMode && (adBiz.length > 0 || deals.length > 0) && (
        <section className="adrow" aria-label="Ads and offers">
          {adBiz.map(b => <AdTile key={b.id} b={b} />)}
          {deals.map((d, i) => <AdTile key={i} d={d} />)}
        </section>
      )}

      {rowsMode && <section className="hero" style={{ '--h': HERO_TINTS[slide] } as CSSProperties}>
        <div>
          <h1>India&rsquo;s Marketplace, <em>Just Around You</em></h1>
          <p className="hero-sub">Show your shop and its website to everyone around you.</p>
          <Link className="btn hero-btn" to="/admin/request">Get your business listed here &rarr;</Link>
        </div>
        <Street />
        <div className="dots">
          {HERO_TINTS.map((_, i) => (
            <button key={i} type="button" aria-label={`Slide ${i + 1}`} aria-current={i === slide} onClick={() => setSlide(i)} />
          ))}
        </div>
      </section>}

      {error && <p className="error" role="alert">{error}</p>}
      <section className="cat-row explore">
        {!rowsMode && <Link to={area ? `/?area=${encodeURIComponent(area)}` : '/'} className="back-link">&larr; All businesses</Link>}
        <h2>{rowsMode ? 'All businesses' : cats.find(c => c.slug === category)?.name ?? 'Search results'}</h2>
        <p className="muted results" role="status">
          {area ? `in ${area} ` : ''}{loading ? 'Searching...' : result ? `${result.total} business${result.total === 1 ? '' : 'es'} ${rowsMode ? 'listed on OnBazr' : 'found'}` : ''}
        </p>
        <ul className="cat-cards">
          {result?.items.map(b => <BusinessCard key={b.id} b={b} cats={cats} />)}
        </ul>
        {result && result.items.length < result.total && (
          <p className="more-wrap"><button type="button" className="btn secondary" disabled={loadingMore} onClick={showMore}>{loadingMore ? 'Loading...' : 'Show more businesses'}</button></p>
        )}
      </section>
      {result && result.items.length === 0 && !loading && <p className="empty">
        {area ? `No businesses listed in ${area} yet. `
          : category ? `No businesses are listed in ${cats.find(c => c.slug === category)?.name ?? 'this category'} yet. Own one? `
          : 'No businesses match your search yet.'}
        {!area && category && <Link to="/admin/request">List my business</Link>}
        {area && <Link to={`/?${new URLSearchParams({ ...(q && { q }), ...(category && { category }), area: '' }).toString().replace(/&?area=$/, '')}`}
          onClick={() => { try { localStorage.removeItem('onbazr.area') } catch { /* private mode */ } }}>Show all of India</Link>}
      </p>}

      <aside className="owner">
        <div><h2>Own a shop listed here?</h2><p>Sign in to update your listing and website.</p></div>
        <Link className="btn" to="/admin/request">List my business</Link>
      </aside>
    </>
  )
}
