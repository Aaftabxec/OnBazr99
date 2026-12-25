import { useEffect, useState, type FormEvent } from 'react'
import { api, type Listing } from '../api'

const PAYMENT_CHOICES = ['UPI', 'Cash', 'Card', 'Bank transfer']
const MAX_KEYWORDS = 30

const parseKeywords = (text: string) =>
  [...new Set(text.split(/[,\n]/).map(k => k.trim().toLowerCase()).filter(k => k.length >= 2))]

export default function ListingForm({ token, id }: { token: string; id: string }) {
  const [listing, setListing] = useState<Listing | null>(null)
  const [area, setArea] = useState('')
  const [tagline, setTagline] = useState('')
  const [keywords, setKeywords] = useState('')
  const [payments, setPayments] = useState<string[]>([])
  const [priceFrom, setPriceFrom] = useState('')
  const [priceTo, setPriceTo] = useState('')
  const [msg, setMsg] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const load = (l: Listing) => {
    setListing(l); setArea(l.area); setTagline(l.tagline); setKeywords(l.keywords.join(', '))
    setPayments(l.paymentOptions); setPriceFrom(l.priceFrom?.toString() ?? ''); setPriceTo(l.priceTo?.toString() ?? '')
  }

  useEffect(() => { api.getListing(token, id).then(load).catch(e => setError(e.message)) }, [token, id])

  const parsed = parseKeywords(keywords)
  const toggle = (p: string) => setPayments(payments.includes(p) ? payments.filter(x => x !== p) : [...payments, p])

  async function save(e: FormEvent) {
    e.preventDefault(); setError(''); setMsg('')
    if (parsed.length > MAX_KEYWORDS) { setError(`Use at most ${MAX_KEYWORDS} keywords.`); return }
    setBusy(true)
    try {
      const saved = await api.saveListing(token, id, {
        area, tagline, keywords: parsed, paymentOptions: payments,
        priceFrom: priceFrom === '' ? null : Number(priceFrom), priceTo: priceTo === '' ? null : Number(priceTo),
      })
      load(saved); setMsg('Saved. Shoppers will find your shop with these details.')
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  if (!listing && !error) return <p>Loading...</p>
  return (
    <form onSubmit={save}>
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {listing && (<>
        <p className="muted">Shown in search results for {listing.name}. To change the shop name, web address or payment status, contact the OnBazr team.</p>
        <div className="cols">
          <label>Area<input required maxLength={120} value={area} onChange={e => setArea(e.target.value)} /></label>
          <label>Tagline<input maxLength={200} value={tagline} onChange={e => setTagline(e.target.value)} /></label>
          <label>Lowest price (Rs)<input type="number" min={0} value={priceFrom} onChange={e => setPriceFrom(e.target.value)} /></label>
          <label>Highest price (Rs)<input type="number" min={0} value={priceTo} onChange={e => setPriceTo(e.target.value)} /></label>
        </div>
        <fieldset>
          <legend>Payment options you accept</legend>
          {PAYMENT_CHOICES.map(p => (
            <label key={p} className="inline"><input type="checkbox" checked={payments.includes(p)} onChange={() => toggle(p)} /> {p}</label>
          ))}
        </fieldset>
        <label>Keywords (separate with commas)
          <textarea rows={3} value={keywords} onChange={e => setKeywords(e.target.value)} placeholder="attar, oud, perfume, gift sets" />
        </label>
        <p className="muted">Shoppers find your shop by these words. {parsed.length} of {MAX_KEYWORDS} used.</p>
        <p>{parsed.map(k => <span key={k} className="chip">{k}</span>)}</p>
        <button className="btn" disabled={busy}>Save changes</button>
      </>)}
    </form>
  )
}
