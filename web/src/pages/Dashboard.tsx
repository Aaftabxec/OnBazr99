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
  const [find, setFind] = useState('')
  const [refreshing, setRefreshing] = useState(false)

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

  async function refreshSites() {
    if (!window.confirm('Publish every template website again with the latest design? What owners entered stays the same.')) return
    setError(''); setMsg(''); setRefreshing(true)
    try {
      const r = await api.refreshSites(session!.token)
      setMsg(`${r.updated} ${r.updated === 1 ? 'website' : 'websites'} updated to the latest design.`
        + (r.skipped.length ? ` Not updated, open and save these: ${r.skipped.join(', ')}.` : ''))
    } catch (e) { setError((e as Error).message) } finally { setRefreshing(false) }
  }

  const awaiting = (b: Managed) => b.status === 'Pending' && !b.paidUntil
  const unbuilt = (b: Managed) => b.hostingMode === 'Hosted' && !b.templateId && b.siteSource !== 'Upload'
  const list = items ?? []
  const stats = [
    { label: staff ? 'Businesses' : 'Your businesses', value: list.length },
    { label: 'Live', value: list.filter(b => b.status === 'Active').length },
    { label: 'Awaiting payment', value: list.filter(awaiting).length },
    { label: 'Website not built', value: list.filter(unbuilt).length },
  ]
  const word = find.trim().toLowerCase()
  const shown = list.filter(b => `${b.name} ${b.subdomain}`.toLowerCase().includes(word))

  const requests = (
    <Requests token={session.token} staff={staff}
      liveIds={new Set(list.filter(b => b.status === 'Active').map(b => b.id))}
      onChanged={() => api.myBusinesses(session.token).then(setItems).catch(e => setError(e.message))} />
  )

  return (
    <div className="dash">
      <div className="dash-head">
        <div>
          <h1>{staff ? 'Dashboard' : 'Your account'}</h1>
          <p>{staff ? 'Manage businesses, websites and payments.' : 'Manage your website, plan and orders.'}</p>
        </div>
        {staff && (
          <div className="dash-actions">
            <Link className="btn" to="/admin/new">+ Add a business</Link>
            {session.role === 'Admin' && <>
              <Link className="btn secondary" to="/admin/staff">Manage staff</Link>
              <button className="btn secondary" disabled={refreshing} onClick={refreshSites}>
                {refreshing ? 'Updating...' : 'Update all websites'}
              </button>
            </>}
          </div>
        )}
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {items && (
        <dl className="stats">
          {stats.map(x => <div key={x.label}><dt>{x.label}</dt><dd>{x.value}</dd></div>)}
        </dl>
      )}
      {!staff && requests}
      <section id="businesses" aria-label="Businesses">
        <div className="list-head">
          <h2>{staff ? 'Businesses on the website' : 'Your business'}</h2>
          {list.length > 1 && <input type="search" className="dash-find" aria-label="Find a business" placeholder="Find a business..."
            value={find} onChange={e => setFind(e.target.value)} />}
        </div>
        {!items && !error && <p className="muted">Loading...</p>}
        {items && items.length === 0 && <p className="muted">{staff ? 'Nothing here yet.' : 'No business is listed on OnBazr for you yet.'}</p>}
        {list.length > 0 && shown.length === 0 && <p className="muted">No business matches &ldquo;{find}&rdquo;.</p>}
        <ul className="biz-grid">
          {shown.map(b => (
            <li key={b.id} className="biz">
              <div className="biz-head">
                <span className="biz-mark" aria-hidden="true">{b.name.trim().charAt(0).toUpperCase()}</span>
                <div>
                  <h3>{b.name}</h3>
                  <div className="muted">{b.subdomain} &middot; {b.siteSource === 'External' ? 'listing only' : unbuilt(b) ? 'website not built' : `site from ${b.siteSource.toLowerCase()}`}</div>
                </div>
                <span className={`chip ${b.status === 'Active' ? '' : 'wait'}`}>{awaiting(b) ? 'Awaiting payment' : b.status}</span>
              </div>
              {b.paidUntil && <PlanStatus paidUntil={b.paidUntil} />}
              <div className="row-actions">
                <Link className="btn" to={`/manage/${b.id}`}>{unbuilt(b) ? 'Build my website' : 'Manage website'}</Link>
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
      </section>
      {staff && requests}
      {session.role === 'Admin' && <DealsEditor token={session.token} />}
    </div>
  )
}
