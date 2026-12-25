import { useCallback, useEffect, useState } from 'react'
import { api, type ShopOrder } from '../api'
import ConfirmDialog, { type Ask } from '../ConfirmDialog'

const NEXT: Record<ShopOrder['status'], { to: string; label: string }[]> = {
  New: [{ to: 'Confirmed', label: 'Confirm order' }, { to: 'Cancelled', label: 'Cancel' }],
  Confirmed: [{ to: 'Completed', label: 'Mark completed' }, { to: 'Cancelled', label: 'Cancel' }],
  Completed: [], Cancelled: [],
}
const rupees = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN')

/** Orders that visitors placed from the shop's website, newest first. */
export default function OrdersPanel({ token, businessId, onCount }: { token: string; businessId: string; onCount?: (newOrders: number) => void }) {
  const [orders, setOrders] = useState<ShopOrder[] | null>(null)
  const [error, setError] = useState('')
  const [busyId, setBusyId] = useState('')
  const [ask, setAsk] = useState<Ask | null>(null)   // the question window, when one is open

  const load = useCallback(() => {
    api.shopOrders(token, businessId).then(list => { setOrders(list); onCount?.(list.filter(o => o.status === 'New').length) })
      .catch(e => setError((e as Error).message))
  }, [token, businessId, onCount])
  useEffect(load, [load])

  async function doMove(o: ShopOrder, to: string) {
    setError(''); setBusyId(o.id)
    try { await api.setOrderStatus(token, businessId, o.id, to); load() }
    catch (e) { setError((e as Error).message) } finally { setBusyId('') }
  }

  function move(o: ShopOrder, to: string) {
    if (to !== 'Cancelled') { void doMove(o, to); return }
    setAsk({
      title: 'Cancel this order?',
      message: `Order ${o.reference} from ${o.customerName} will be marked as cancelled. This cannot be undone.`,
      confirmLabel: 'Cancel order', danger: true,
      onConfirm: () => { void doMove(o, to) },
    })
  }

  return (
    <div className="orders">
      {ask && <ConfirmDialog ask={ask} onCancel={() => setAsk(null)} />}
      <p className="muted">
        Orders your visitors place from your website show up here. Call the customer to confirm, then take payment at the shop or on delivery.
        OnBazr does not collect money for these orders.
      </p>
      <p><button type="button" className="btn secondary" onClick={load}>Refresh</button></p>
      {error && <p className="error" role="alert">{error}</p>}
      {orders && orders.length === 0 && <p className="muted">No orders yet. They will appear here as soon as someone orders.</p>}
      <ul className="rows">
        {orders?.map(o => (
          <li key={o.id} className="row order">
            <div>
              <strong>{o.customerName}</strong> <span className={`chip${o.status === 'Cancelled' ? ' bad' : ''}`}>{o.status}</span>
              <span className="muted"> &middot; {o.reference} &middot; {new Date(o.createdAt).toLocaleString()}</span>
              <div>Phone: <a href={`tel:${o.phone.replace(/[^\d+]/g, '')}`}>{o.phone}</a></div>
              {o.address && <div>Address: {o.address}</div>}
              {o.note && <div>Note: {o.note}</div>}
              <ul className="order-lines">
                {o.lines.map(l => <li key={l.name}>{l.quantity} &times; {l.name}{l.price ? ` (${l.price})` : ''}</li>)}
              </ul>
              {o.totalPaise !== null && <div><strong>Total about {rupees(o.totalPaise)}</strong></div>}
            </div>
            <div>
              {NEXT[o.status].map(n => (
                <button key={n.to} type="button" className={`btn${n.to === 'Cancelled' ? ' secondary' : ''}`}
                  disabled={busyId === o.id} onClick={() => move(o, n.to)}>{n.label}</button>
              ))}
            </div>
          </li>
        ))}
      </ul>
    </div>
  )
}
