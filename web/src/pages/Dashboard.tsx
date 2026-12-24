import { useEffect, useState } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { api, type Managed } from '../api'
import { useAuth } from '../auth'
import DealsEditor from './DealsEditor'
import PayButton from './PayButton'
import PlanStatus from './PlanStatus'
import Requests from './Requests'

export default function Dashboard() {
  const { session } = useAuth()
  const [items, setItems] = useState<Managed[] | null>(null)
  const [error, setError] = useState('')
  const [msg, setMsg] = useState('')

  useEffect(() => {
    if (session) api.myBusinesses(session.token).then(setItems).catch(e => setError(e.message))
  }, [session])

  if (!session) return <Navigate to="/login" replace />
  const staff = session.role !== 'Owner'

  async function pay(b: Managed) {
    setError(''); setMsg('')
    try {
      const r = await api.recordPayment(session!.token, b.id)
      setMsg(`${b.name}: payment recorded, live until ${new Date(r.paidUntil).toLocaleDateString()}.`)
      setItems(await api.myBusinesses(session!.token))
    } catch (e) { setError((e as Error).message) }
  }

  return (
    <div className="panel">
      <h2>{staff ? 'All businesses' : 'Your account'}</h2>
      {staff && <p><Link className="btn" to="/admin/new">Add a business</Link>
        {session.role === 'Admin' && <> <Link className="btn secondary" to="/admin/staff">Manage staff</Link></>}
        {' '}<a className="btn secondary" href="#businesses">Jump to the list</a></p>}
      {!staff && items?.filter(b => b.paidUntil).map(b => (
        <section key={b.id} aria-label={`Plan for ${b.name}`}>
          <h3>Your plan: {b.name}</h3>
          <PlanStatus paidUntil={b.paidUntil!} />
        </section>
      ))}
      <Requests token={session.token} staff={staff}
        liveIds={new Set((items ?? []).filter(b => b.status === 'Active').map(b => b.id))}
        onChanged={() => api.myBusinesses(session.token).then(setItems).catch(e => setError(e.message))} />
      {session.role === 'Admin' && <DealsEditor token={session.token} />}
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      <div id="businesses" className="list-head">
        <h3>{staff ? 'Businesses on the website' : 'Your business'}</h3>
        {staff && <Link className="btn" to="/admin/new">+ Add a business</Link>}
      </div>
      {items && items.length === 0 && <p className="muted">{staff ? 'Nothing here yet.' : 'No business is listed on OnBazr for you yet.'}</p>}
      <ul className="rows">
        {items?.map(b => (
          <li key={b.id} className="row">
            <div>
              <strong>{b.name}</strong> <span className="chip">{b.status === 'Pending' && !b.paidUntil ? 'Awaiting payment' : b.status}</span>
              <div className="muted">{b.subdomain} &middot; {b.siteSource === 'External' ? 'listing only' : `site from ${b.siteSource.toLowerCase()}`}</div>
              {staff && b.paidUntil && <PlanStatus paidUntil={b.paidUntil} />}
            </div>
            <div className="row-actions">
              <Link className="btn" to={`/manage/${b.id}`}>
                {b.hostingMode === 'Hosted' && !b.templateId && b.siteSource !== 'Upload' ? 'Build my website' : 'Manage website'}
              </Link>
              {b.hostingMode === 'Hosted' && b.status === 'Active' && <a className="btn secondary" href={`/sites/${b.subdomain}/`} target="_blank" rel="noopener noreferrer">View site</a>}
              {staff && <button className="btn secondary" disabled={!!b.paidUntil && new Date(b.paidUntil).getTime() - Date.now() > 30 * 86_400_000}
                title="Renewal opens 30 days before the due date" onClick={() => pay(b)}>Record payment</button>}
              {!staff && <PayButton token={session.token} businessId={b.id} name={b.name} renew={b.status === 'Active'}
                onError={setError}
                onPaid={async until => {
                  setMsg(`${b.name}: payment received. Your business is live until ${new Date(until).toLocaleDateString()}.`)
                  setItems(await api.myBusinesses(session.token))
                }} />}
            </div>
          </li>
        ))}
      </ul>
    </div>
  )
}
