import { useCallback, useEffect, useState } from 'react'
import { Link, Navigate, useSearchParams } from 'react-router-dom'
import { api, type Managed } from '../api'
import { useAuth } from '../auth'
import BusinessDetails from './BusinessDetails'
import DealsEditor from './DealsEditor'
import ConfirmDialog, { type Ask } from '../ConfirmDialog'
import OrderInsights from './OrderInsights'
import PayButton from './PayButton'
import Requests from './Requests'

import { dayText, oneYearBefore, whenText } from '../dates'

/** When the paid year ends, with the exact date and time and how long is left. */
function DueLine({ paidUntil, paidOn, now }: { paidUntil: string | null; paidOn?: string | null; now: number }) {
  if (!paidUntil) return <div className="due wait">Not on the website yet. It goes live as soon as the yearly fee is paid.</div>
  const left = new Date(paidUntil).getTime() - now
  if (left <= 0) return <div className="due late">Expired on {whenText(paidUntil)}. The website is hidden until you renew.</div>
  const days = Math.floor(left / 86_400_000), hours = Math.floor((left % 86_400_000) / 3_600_000)
  const left_ = days > 0 ? `${days} day${days === 1 ? '' : 's'} left` : `${hours} hour${hours === 1 ? '' : 's'} left`
  return <div className={days <= 30 ? 'due soon' : 'due ok'}>
    Live. Paid on <strong>{whenText(paidOn ?? oneYearBefore(paidUntil))}</strong> (valid for one year).<br />
    Next payment due on <strong>{whenText(paidUntil)}</strong> ({left_}).
  </div>
}

/** The payment column of the staff table. */
function Payment({ paidUntil, paidOn, now }: { paidUntil: string | null; paidOn?: string | null; now: number }) {
  if (!paidUntil) return <span className="node muted">Not paid yet</span>
  const left = new Date(paidUntil).getTime() - now
  const days = Math.floor(left / 86_400_000)
  return <>
    <span className={`node left ${left <= 0 ? 'late' : days <= 30 ? 'soon' : ''}`}>{left <= 0 ? 'Expired' : days > 0 ? `${days} day${days === 1 ? '' : 's'} left` : 'Due today'}</span>
    <ul className="tree">
      <li><span className="key">Paid</span><span>{dayText(paidOn ?? oneYearBefore(paidUntil))}</span></li>
      <li><span className="key">Due</span><span>{dayText(paidUntil)}</span></li>
    </ul>
  </>
}

export default function Dashboard() {
  const { session } = useAuth()
  const [items, setItems] = useState<Managed[] | null>(null)
  const [error, setError] = useState('')
  const [msg, setMsg] = useState('')
  const [ask, setAsk] = useState<Ask | null>(null)   // the question window, when one is open
  const [params] = useSearchParams()
  const [viewing, setViewing] = useState<Managed | null>(null)   // the business whose details are open
  const closeDetails = useCallback(() => setViewing(null), [])
  const [reminding, setReminding] = useState<string | null>(null)   // the shop whose reminder email is being sent
  const [now, setNow] = useState(() => Date.now())   // ticks so buttons and due times update by themselves
  useEffect(() => { const t = setInterval(() => setNow(Date.now()), 15_000); return () => clearInterval(t) }, [])

  useEffect(() => {
    if (session) api.myBusinesses(session.token).then(setItems).catch(e => setError(e.message))
  }, [session])

  if (!session) return <Navigate to="/login" replace />
  const staff = session.role !== 'Owner'
  const isAdmin = session.role === 'Admin'

  // Which section staff are looking at. It lives in the address (?tab=...), so a reload or the Back button keeps it.
  const wanted = params.get('tab')
  const tab = wanted === 'businesses' || (wanted === 'deals' && isAdmin) ? wanted : 'requests'
  // Owners open on their orders. Requests and the business card sit behind "Manage business" (?view=manage).
  // An owner with no business yet goes straight there, since requesting one is all they can do.
  const ownerManage = !staff && (params.get('view') === 'manage' || (items !== null && items.length === 0))
  const overview = !staff && items !== null && items.length > 0 && !ownerManage
  const show = (t: string) => staff ? tab === t : ownerManage

  // Live = approved and the paid year has not ended. Waiting for payment = not live yet (never paid, or the year ran out) and not suspended.
  const isLive = (b: Managed) => b.status === 'Active' && !!b.paidUntil && new Date(b.paidUntil).getTime() > now
  const liveCount = (items ?? []).filter(isLive).length
  const waiting = (b: Managed) => !isLive(b) && b.status !== 'Suspended'
  const waitingCount = (items ?? []).filter(waiting).length

  async function pay(b: Managed) {
    setError(''); setMsg('')
    try {
      const r = await api.recordPayment(session!.token, b.id)
      setMsg(`${b.name}: payment recorded on ${dayText(new Date())}, valid for one year. Next payment due on ${dayText(r.paidUntil)}.`)
      setItems(await api.myBusinesses(session!.token))
    } catch (e) { setError((e as Error).message) }
  }

  async function remind(b: Managed) {
    setError(''); setMsg(''); setReminding(b.id)
    try {
      const r = await api.sendPaymentReminder(session!.token, b.id)
      const who = `${r.ownerName || 'the owner'} (${r.sentTo})`
      setAsk(r.delivered ? {
        title: 'Email sent',
        message: `A reminder was sent to ${who}. It tells them that ${b.name} is waiting for payment to go live on OnBazr.`,
        confirmLabel: 'OK', infoOnly: true, onConfirm: () => {},
      } : {
        title: 'Email not delivered',
        message: `The OnBazr email account is not connected yet, so nothing was sent to ${who}. Save its Gmail App password once (run scripts\\set-email-password.ps1), restart the API, then press Email reminder again.`,
        confirmLabel: 'OK', infoOnly: true, onConfirm: () => {},
      })
    } catch (e) {
      setAsk({ title: 'Email not sent', message: (e as Error).message, confirmLabel: 'OK', infoOnly: true, onConfirm: () => {} })
    }
    finally { setReminding(null) }
  }

  function remove(b: Managed) {
    setAsk({
      title: `Remove "${b.name}"?`,
      message: 'Its website, orders, payment records and logins will be deleted from OnBazr for good. This cannot be undone.',
      confirmLabel: 'Remove business', danger: true,
      onConfirm: async () => {
        setError(''); setMsg('')
        try {
          await api.removeBusiness(session!.token, b.id)
          setMsg(`${b.name} was removed.`)
          setItems(await api.myBusinesses(session!.token))
        } catch (e) { setError((e as Error).message) }
      },
    })
  }

  function actionsFor(b: Managed) {
    return (
      <div className="row-actions">
              <Link className="btn" to={`/manage/${b.id}`}>
                {b.hostingMode === 'Hosted' && !b.templateId && b.siteSource !== 'Upload' ? 'Build my website' : 'Manage website'}
              </Link>
              {b.hostingMode === 'Hosted' && b.status === 'Active' && <a className="btn secondary" href={`/sites/${b.subdomain}/`} target="_blank" rel="noopener noreferrer">View site</a>}
              {staff && (b.paidUntil && new Date(b.paidUntil).getTime() > now
                ? <button className="btn paid" disabled title="Already paid. A new payment can be recorded when the due time arrives.">&#10003; Paid until {whenText(b.paidUntil)}</button>
                : <button className="btn secondary" onClick={() => pay(b)}>Record payment</button>)}
              {staff && waiting(b) && <button className="btn secondary" disabled={reminding === b.id} onClick={() => remind(b)}
                title="Email the owner that this website is waiting for payment to go live">
                {reminding === b.id ? 'Sending\u2026' : '\u2709 Email reminder'}</button>}
              {session!.role === 'Admin' && <button className="btn danger" onClick={() => remove(b)}>Remove business</button>}
              {!staff && <PayButton token={session!.token} businessId={b.id} name={b.name} renew={b.status === 'Active'} paidUntil={b.paidUntil} now={now}
                onError={setError}
                onPaid={async until => {
                  setMsg(`${b.name}: payment received on ${dayText(new Date())}. Your website is live for one year. Next payment due on ${dayText(until)}.`)
                  setItems(await api.myBusinesses(session!.token))
                }} />}
            </div>
    )
  }

  return (
    // The side pane (sections, Orders / Manage business) and the top bar come from the signed-in layout, see Workspace.tsx.
    <div className="panel">
      {ask && <ConfirmDialog ask={ask} onCancel={() => setAsk(null)} />}
      {viewing && <BusinessDetails token={session.token} business={viewing} onClose={closeDetails}
        status={isLive(viewing) ? 'Live' : viewing.status === 'Suspended' ? 'Suspended' : 'Awaiting payment'} />}
      <h2>{staff ? (tab === 'deals' ? 'Deals / Offers' : tab === 'businesses' ? 'Businesses' : 'Requests') : ownerManage ? 'Manage business' : 'Orders'}</h2>
      {overview && items && <OrderInsights token={session.token} shops={items} />}
      <div className="dash-main">
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {show('requests') && <Requests token={session.token} staff={staff}
        liveIds={new Set((items ?? []).filter(b => b.status === 'Active').map(b => b.id))}
        onChanged={() => api.myBusinesses(session.token).then(setItems).catch(e => setError(e.message))} />}
      {isAdmin && show('deals') && <DealsEditor token={session.token} />}
      {show('businesses') && <>
      {staff && items && (
        <div className="stats" aria-label="Business summary">
          <div className="stat"><span className="stat-num">{items.length}</span><span className="stat-label">Listed</span></div>
          <div className="stat live"><span className="stat-num">{liveCount}</span><span className="stat-label">Live</span></div>
          <div className="stat wait"><span className="stat-num">{waitingCount}</span><span className="stat-label">Waiting for payment</span></div>
        </div>
      )}
      <div id="businesses" className="list-head">
        <h3>{staff ? 'Businesses on the website' : 'Your business'}</h3>
      </div>
      {items && items.length === 0 && <p className="muted">{staff ? 'Nothing here yet.' : 'No business is listed on OnBazr for you yet.'}</p>}
      {staff ? items && items.length > 0 && (
        <div className="biz-table-wrap">
          <table className="biz-table">
            <thead>
              <tr><th scope="col">Business</th><th scope="col">Status</th><th scope="col">Payment</th><th scope="col">Actions</th></tr>
            </thead>
            <tbody>
              {items.map(b => (
                <tr key={b.id} className="opens" onClick={e => { if (!(e.target as HTMLElement).closest('a, button')) setViewing(b) }}>
                  <td>
                    <button type="button" className="node biz-name" onClick={() => setViewing(b)} title="View business details">{b.name}</button>
                    <ul className="tree">
                      <li>{b.subdomain}</li>
                      <li>{b.siteSource === 'External' ? 'Listing only' : `Site from ${b.siteSource.toLowerCase()}`}</li>
                    </ul>
                  </td>
                  <td>
                    <span className={`status ${isLive(b) ? 'live' : b.status === 'Suspended' ? 'off' : 'wait'}`}>
                      {isLive(b) ? 'Live' : b.status === 'Suspended' ? 'Suspended' : 'Awaiting payment'}
                    </span>
                  </td>
                  <td><Payment paidUntil={b.paidUntil} paidOn={b.paidOn} now={now} /></td>
                  <td>{actionsFor(b)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      ) : (
      <ul className="rows">
        {items?.map(b => (
          <li key={b.id} className="row">
            <div>
              <strong>{b.name}</strong> <span className="chip">{b.status === 'Pending' && !b.paidUntil ? 'Awaiting payment' : b.status}</span>
              {waiting(b) && <span className="badge-wait" title="Waiting for payment to go live on OnBazr">&#9203; Waiting for payment</span>}
              <div className="muted">{b.subdomain} &middot; {b.siteSource === 'External' ? 'listing only' : `site from ${b.siteSource.toLowerCase()}`}
</div>
              <DueLine paidUntil={b.paidUntil} paidOn={b.paidOn} now={now} />
            </div>
            {actionsFor(b)}
          </li>
        ))}
      </ul>
      )}
      </>}
      </div>
    </div>
  )
}
