import { useCallback, useEffect, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, type BizRequest, type Category } from '../api'

const FEE = 'Annual fee: ₹5,000 + GST. '
const when = (s: string) => new Date(s).toLocaleDateString()

/** Owners follow their requests here. Staff review everyone's: approve, say how to pay, or reject with a reason. */
export default function Requests({ token, staff, liveIds, onChanged }:
  { token: string; staff: boolean; liveIds: Set<string>; onChanged: () => void }) {
  const [items, setItems] = useState<BizRequest[] | null>(null)
  const [cats, setCats] = useState<Category[]>([])
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [error, setError] = useState('')
  const [msg, setMsg] = useState('')
  const [busy, setBusy] = useState('')

  const load = useCallback(() => api.requests(token).then(setItems).catch(e => setError(e.message)), [token])
  useEffect(() => { load(); api.categories().then(setCats).catch(() => {}) }, [load])

  const catName = (id: string) => cats.find(c => c.id === id)?.name ?? ''

  async function review(r: BizRequest, approve: boolean) {
    setError(''); setMsg(''); setBusy(r.id)
    const note = notes[r.id] ?? (approve ? FEE + 'Pay as the OnBazr team tells you. Your business goes live once we record your payment.' : '')
    try {
      await (approve ? api.approveRequest(token, r.id, note) : api.rejectRequest(token, r.id, note))
      setMsg(approve
        ? `${r.name} is approved. It goes live when you record its payment in the list of businesses.`
        : `${r.name} was rejected.`)
      await load(); onChanged()
    } catch (e) { setError((e as Error).message) } finally { setBusy('') }
  }

  if (!items) return error ? <p className="error" role="alert">{error}</p> : null
  const open = items.filter(r => r.status === 'Submitted')
  if (staff ? items.length === 0 : false) return null
  return (
    <section className="requests" aria-label="Business requests">
      <div className="list-head">
        <h3>{staff ? `Requests to list a business${open.length ? ` (${open.length} waiting)` : ''}` : 'Your requests'}</h3>
        {!staff && <Link className="btn" to="/admin/request">+ Request to list my business</Link>}
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {!staff && items.length === 0 && (
        <p className="muted">You have not asked to list a business yet. Send a request and the OnBazr team will reply here.</p>
      )}
      <ul className="rows">
        {items.map(r => (
          <li key={r.id} className="row request">
            <div>
              <strong>{r.name}</strong>{' '}
              <span className={`chip ${r.status === 'Rejected' ? 'bad' : ''}`}>
                {r.status === 'Submitted' ? 'Waiting for review'
                  : r.status === 'Approved' ? (r.businessId && liveIds.has(r.businessId) ? 'Approved: live on OnBazr' : 'Approved: payment due')
                  : 'Rejected'}
              </span>
              <div className="muted">
                {r.subdomain} &middot; {catName(r.categoryId)} &middot; {r.area} &middot; sent {when(r.createdAt)}
                {r.hostingMode === 'ListingOnly' && <> &middot; listing only ({r.externalUrl})</>}
              </div>
              {staff && <div className="muted">From {r.requesterName} ({r.requesterEmail})</div>}
              {r.tagline && <div>{r.tagline}</div>}
              {r.message && <div className="muted">&ldquo;{r.message}&rdquo;</div>}
              {r.status !== 'Submitted' && r.reviewNote && !(r.businessId && liveIds.has(r.businessId)) && (
                <p className={r.status === 'Approved' ? 'ok' : 'error'}>
                  <strong>{r.status === 'Approved' ? 'How to pay: ' : 'Reason: '}</strong>{r.reviewNote}
                </p>
              )}
              {!staff && r.status === 'Approved' && !(r.businessId && liveIds.has(r.businessId)) && (
                <p className="muted">You can already build your website from a template: press <em>Build my website</em> below. It goes live once your payment is recorded.</p>
              )}
              {staff && r.status === 'Submitted' && (
                <label>Note to {r.requesterName || 'them'} (how to pay if approving, the reason if rejecting)
                  <textarea rows={2} maxLength={500}
                    placeholder={FEE + 'Pay as the OnBazr team tells you. Your business goes live once we record your payment.'}
                    value={notes[r.id] ?? ''} onChange={e => setNotes({ ...notes, [r.id]: e.target.value })} />
                </label>
              )}
            </div>
            {staff && r.status === 'Submitted' && (
              <div>
                <button className="btn" disabled={busy === r.id} onClick={() => review(r, true)}>Approve</button>
                <button className="btn secondary" disabled={busy === r.id} onClick={() => review(r, false)}>Reject</button>
              </div>
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}
