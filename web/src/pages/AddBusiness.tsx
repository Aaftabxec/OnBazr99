import { useEffect, useState, type FormEvent } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { api, type Category } from '../api'
import { useAuth } from '../auth'

const empty = {
  name: '', subdomain: '', categoryId: '', area: '', tagline: '', keywords: '', paymentOptions: '',
  priceFrom: '', priceTo: '', hostingMode: '0', externalUrl: '', customDomain: '', ownerEmail: '', ownerName: '', ownerPassword: '',
}

export default function AddBusiness() {
  const { session } = useAuth()
  const [cats, setCats] = useState<Category[]>([])
  const [form, setForm] = useState(empty)
  const [msg, setMsg] = useState('')
  const [error, setError] = useState('')
  const [lastId, setLastId] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { api.categories().then(c => { setCats(c) }).catch(() => {}) }, [])
  if (!session) return <Navigate to="/login" replace />
  if (session.role === 'Owner') return <Navigate to="/admin" replace />

  const set = (k: keyof typeof empty) => (e: { target: { value: string } }) => setForm({ ...form, [k]: e.target.value })
  const list = (s: string) => s.split(',').map(x => x.trim()).filter(Boolean)
  const num = (s: string) => (s === '' ? null : Number(s))

  async function submit(e: FormEvent) {
    e.preventDefault(); setError(''); setMsg(''); setBusy(true)
    const listing = form.hostingMode === '1'
    try {
      const r = await api.register(session!.token, {
        name: form.name, subdomain: form.subdomain, categoryId: form.categoryId,
        area: form.area, tagline: form.tagline, keywords: list(form.keywords), paymentOptions: list(form.paymentOptions),
        priceFrom: num(form.priceFrom), priceTo: num(form.priceTo),
        siteSource: listing ? 2 : 0, hostingMode: Number(form.hostingMode),
        externalUrl: listing ? form.externalUrl : null, customDomain: !listing && form.customDomain ? form.customDomain : null,
        ownerEmail: form.ownerEmail, ownerName: form.ownerName, ownerPassword: form.ownerPassword || null,
      })
      setLastId(r.id); setMsg('Business added. Record the annual payment to make it live.'); setForm(empty)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  async function pay() {
    setError('')
    try { const r = await api.recordPayment(session!.token, lastId); setMsg(`Payment recorded. Live until ${new Date(r.paidUntil).toLocaleDateString()}.`); setLastId('') }
    catch (err) { setError((err as Error).message) }
  }

  return (
    <form className="panel" onSubmit={submit}>
      <Link className="btn secondary back" to="/admin">&larr; Back</Link>
      <h2>Add a business</h2>
      <div className="cols">
        <label>Business name<input required value={form.name} onChange={set('name')} /></label>
        <label>Subdomain<input required value={form.subdomain} onChange={set('subdomain')} placeholder="lakhani" /></label>
        <label>Category
          <select required value={form.categoryId} onChange={set('categoryId')}>
            <option value="">Select</option>
            {cats.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
        <label>Area<input required value={form.area} onChange={set('area')} /></label>
        <label>Tagline<input value={form.tagline} onChange={set('tagline')} /></label>
        <label>Search keywords (comma separated)<input value={form.keywords} onChange={set('keywords')} /></label>
        <label>Payment options (comma separated)<input value={form.paymentOptions} onChange={set('paymentOptions')} placeholder="UPI, Cash" /></label>
        <label>Price from (Rs)<input type="number" min={0} value={form.priceFrom} onChange={set('priceFrom')} /></label>
        <label>Price to (Rs)<input type="number" min={0} value={form.priceTo} onChange={set('priceTo')} /></label>
        <label>Site hosting
          <select value={form.hostingMode} onChange={set('hostingMode')}>
            <option value="0">Hosted by OnBazr</option>
            <option value="1">Listing only (own site elsewhere)</option>
          </select>
        </label>
        {form.hostingMode === '1'
          ? <label>Website URL<input required type="url" value={form.externalUrl} onChange={set('externalUrl')} /></label>
          : <label>Own domain (optional)<input value={form.customDomain} onChange={set('customDomain')} /></label>}
        <label>Owner email<input required type="email" value={form.ownerEmail} onChange={set('ownerEmail')} /></label>
        <label>Owner name<input required value={form.ownerName} onChange={set('ownerName')} /></label>
        <label>Owner password (8 or more characters; leave empty if the owner already has a login)
          <input type="password" minLength={8} maxLength={128} autoComplete="new-password" value={form.ownerPassword} onChange={set('ownerPassword')} />
        </label>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      <button className="btn" disabled={busy}>Add business</button>
      {lastId && <button type="button" className="btn secondary" onClick={pay}>Record annual payment</button>}
    </form>
  )
}
