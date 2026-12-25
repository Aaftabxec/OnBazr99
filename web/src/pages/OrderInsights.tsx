import { useCallback, useEffect, useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { api, type Managed, type ShopOrder } from '../api'
import ConfirmDialog, { type Ask } from '../ConfirmDialog'

type Entry = { shop: Managed; orders: ShopOrder[] }
const rupees = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN')

/** What an owner wants to know about orders: how many came in, how many are done, and the new requests waiting for them. */
export default function OrderInsights({ token, shops }: { token: string; shops: Managed[] }) {
  const [entries, setEntries] = useState<Entry[] | null>(null)
  const [showRequests, setShowRequests] = useState(false)
  const [busyId, setBusyId] = useState('')
  const [error, setError] = useState('')
  const [ask, setAsk] = useState<Ask | null>(null)
  const key = shops.map(s => s.id).join(',')

  const load = useCallback(() => {
    return Promise.all(shops.map(async shop => {
      // A shop whose orders cannot be read yet (for example not live) simply counts as zero.
      const orders: ShopOrder[] = await api.shopOrders(token, shop.id).catch(() => [])
      return { shop, orders }
    })).then(setEntries)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token, key])
  useEffect(() => { void load() }, [load])

  const counts = useMemo(() => (entries ?? []).map(({ shop, orders }) => {
    const n = (st: ShopOrder['status']) => orders.filter(o => o.status === st).length
    return { id: shop.id, name: shop.name, placed: orders.length, fulfilled: n('Completed'), open: n('New') + n('Confirmed'), fresh: n('New'), cancelled: n('Cancelled') }
  }), [entries])

  // New orders are the requests waiting for the owner, newest first.
  const requests = useMemo(() => (entries ?? [])
    .flatMap(({ shop, orders }) => orders.filter(o => o.status === 'New').map(o => ({ shop, o })))
    .sort((a, b) => new Date(b.o.createdAt).getTime() - new Date(a.o.createdAt).getTime()), [entries])

  async function doMove(shop: Managed, o: ShopOrder, to: string) {
    setError(''); setBusyId(o.id)
    try { await api.setOrderStatus(token, shop.id, o.id, to); await load() }
    catch (e) { setError((e as Error).message) } finally { setBusyId('') }
  }
  function decline(shop: Managed, o: ShopOrder) {
    setAsk({
      title: 'Decline this order?',
      message: `Order ${o.reference} from ${o.customerName} will be marked as cancelled. This cannot be undone.`,
      confirmLabel: 'Cancel order', danger: true,
      onConfirm: () => { void doMove(shop, o, 'Cancelled') },
    })
  }

  if (!entries) return null
  const sum = (f: (c: (typeof counts)[number]) => number) => counts.reduce((t, c) => t + f(c), 0)
  const placed = sum(c => c.placed), fulfilled = sum(c => c.fulfilled), open = sum(c => c.open)
  const cancelled = sum(c => c.cancelled), fresh = sum(c => c.fresh)
  const counted = placed - cancelled   // cancelled orders are not expected to be fulfilled
  const rate = counted > 0 ? Math.round((fulfilled / counted) * 100) : 0
  const firstFresh = counts.find(c => c.fresh > 0)

  return (
    <section className="insights" aria-label="Orders at a glance">
      {ask && <ConfirmDialog ask={ask} onCancel={() => setAsk(null)} />}
      <div className="insights-head">
        <h3>Orders at a glance</h3>
        <button type="button" className="btn small" aria-expanded={showRequests} onClick={() => setShowRequests(v => !v)}>
          Order requests{requests.length > 0 ? ` (${requests.length})` : ''}
        </button>
      </div>

      {showRequests && (
        <div className="requests-box" role="region" aria-label="Order requests">
          <p className="muted">New orders from your websites. Call the customer to confirm, then take payment at the shop or on delivery. OnBazr does not collect money for these orders.</p>
          {error && <p className="error" role="alert">{error}</p>}
          {requests.length === 0 && <p className="muted">No order requests are waiting. New orders will show up here.</p>}
          <ul className="rows">
            {requests.map(({ shop, o }) => (
              <li key={o.id} className="row order">
                <div>
                  <strong>{o.customerName}</strong> <span className="chip">New</span>
                  <span className="muted"> &middot; {o.reference} &middot; {new Date(o.createdAt).toLocaleString()}</span>
                  {shops.length > 1 && <div className="muted">For {shop.name}</div>}
                  <div>Phone: <a href={`tel:${o.phone.replace(/[^\d+]/g, '')}`}>{o.phone}</a></div>
                  {o.address && <div>Address: {o.address}</div>}
                  {o.note && <div>Note: {o.note}</div>}
                  <ul className="order-lines">
                    {o.lines.map(l => <li key={l.name}>{l.quantity} &times; {l.name}{l.price ? ` (${l.price})` : ''}</li>)}
                  </ul>
                  {o.totalPaise !== null && <div><strong>Total about {rupees(o.totalPaise)}</strong></div>}
                </div>
                <div>
                  <button type="button" className="btn" disabled={busyId === o.id} onClick={() => void doMove(shop, o, 'Confirmed')}>Confirm order</button>
                  <button type="button" className="btn secondary" disabled={busyId === o.id} onClick={() => decline(shop, o)}>Decline</button>
                </div>
              </li>
            ))}
          </ul>
          {requests.length > 0 && <p className="muted">Confirmed orders move to Still open. Mark them completed from Manage business, then Manage website, then Orders.</p>}
        </div>
      )}

      <div className="stats four">
        <div className="stat"><span className="stat-num">{placed}</span><span className="stat-label">Orders placed</span></div>
        <div className="stat live"><span className="stat-num">{fulfilled}</span><span className="stat-label">Fulfilled</span></div>
        <div className="stat wait"><span className="stat-num">{open}</span><span className="stat-label">Still open</span></div>
        <div className="stat"><span className="stat-num">{cancelled}</span><span className="stat-label">Cancelled</span></div>
      </div>

      {placed === 0 ? (
        <p className="muted">No orders yet. When customers place orders on your website, they show up here.</p>
      ) : (
        <>
          <div className="meter" role="img" aria-label={`${rate} percent of orders fulfilled`}>
            <span style={{ width: `${rate}%` }} />
          </div>
          <p className="muted meter-text">{fulfilled} of {counted} orders fulfilled ({rate}%)</p>
        </>
      )}

      {fresh > 0 && firstFresh && !showRequests && (
        <p className="notice">
          <strong>{fresh} new order{fresh === 1 ? '' : 's'}</strong> waiting for you to confirm.{' '}
          <button type="button" className="link" onClick={() => setShowRequests(true)}>Show order requests</button>
        </p>
      )}

      {counts.length > 1 && (
        <table className="insight-table">
          <thead><tr><th>Shop</th><th>Placed</th><th>Fulfilled</th><th>Open</th></tr></thead>
          <tbody>
            {counts.map(c => (
              <tr key={c.id}>
                <td><Link to={`/manage/${c.id}?tab=orders`}>{c.name}</Link></td>
                <td>{c.placed}</td><td>{c.fulfilled}</td><td>{c.open}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </section>
  )
}
