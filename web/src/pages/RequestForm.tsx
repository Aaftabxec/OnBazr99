import { useEffect, useState, type FormEvent } from 'react'
import { Link, Navigate, useNavigate } from 'react-router-dom'
import { api, type Category } from '../api'
import { useAuth } from '../auth'

const empty = {
  name: '', subdomain: '', categoryId: '', area: '', tagline: '', hostingMode: '0', externalUrl: '', message: '',
}

/** A business owner asks to be listed. Nothing goes live until the OnBazr team approves and the payment is recorded. */
export default function RequestForm() {
  const { session } = useAuth()
  const nav = useNavigate()
  const [cats, setCats] = useState<Category[]>([])
  const [form, setForm] = useState(empty)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => { api.categories().then(setCats).catch(() => {}) }, [])
  if (!session) return <Navigate to="/login" replace state={{ from: '/admin/request' }} />

  const set = (k: keyof typeof empty) => (e: { target: { value: string } }) => setForm({ ...form, [k]: e.target.value })
  const listing = form.hostingMode === '1'

  async function submit(e: FormEvent) {
    e.preventDefault(); setError(''); setBusy(true)
    try {
      await api.submitRequest(session!.token, {
        name: form.name, subdomain: form.subdomain.trim().toLowerCase(), categoryId: form.categoryId,
        area: form.area, tagline: form.tagline, hostingMode: Number(form.hostingMode),
        externalUrl: listing ? form.externalUrl : null, message: form.message,
      })
      nav('/admin?view=manage')   // shows the new request under Manage business
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <form className="panel" onSubmit={submit}>
      <Link className="btn secondary back" to="/admin">&larr; Back</Link>
      <h2>Request to list your business</h2>
      <p className="muted">
        Tell us about your business. The OnBazr team will look at it and reply here. If it is approved you will be asked
        for the yearly fee, and your business goes live on OnBazr once we have recorded your payment.
      </p>
      <div className="cols">
        <label>Business name<input required maxLength={160} value={form.name} onChange={set('name')} /></label>
        <label>Web address (letters, numbers and dashes)
          <input required maxLength={30} value={form.subdomain} onChange={set('subdomain')} placeholder="lakhani" />
        </label>
        <label>Category
          <select required value={form.categoryId} onChange={set('categoryId')}>
            <option value="">Select</option>
            {cats.map(c => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </label>
        <label>Area<input required maxLength={120} value={form.area} onChange={set('area')} /></label>
        <label>Tagline<input maxLength={200} value={form.tagline} onChange={set('tagline')} /></label>
        <label>Your website
          <select value={form.hostingMode} onChange={set('hostingMode')}>
            <option value="0">Build or upload it on OnBazr</option>
            <option value="1">I already have a website (list it only)</option>
          </select>
        </label>
        {listing && <label>Website address<input required type="url" value={form.externalUrl} onChange={set('externalUrl')} placeholder="https://" /></label>}
      </div>
      <label>Message to the OnBazr team (optional)
        <textarea rows={3} maxLength={500} value={form.message} onChange={set('message')} />
      </label>
      {error && <p className="error" role="alert">{error}</p>}
      <button className="btn" disabled={busy}>Send request</button>
    </form>
  )
}
