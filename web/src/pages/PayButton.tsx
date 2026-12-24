import { useEffect, useState } from 'react'
import { api, type PaymentQuote } from '../api'
import { DemoCheckout, PaymentSuccess } from './CheckoutDialogs'

declare global { interface Window { Razorpay?: new (o: Record<string, unknown>) => { open: () => void; on: (e: string, f: () => void) => void } } }

const rupees = (paise: number) => '₹' + (paise / 100).toLocaleString('en-IN')

function loadCheckout(): Promise<void> {
  if (window.Razorpay) return Promise.resolve()
  return new Promise((resolve, reject) => {
    const s = document.createElement('script')
    s.src = 'https://checkout.razorpay.com/v1/checkout.js'
    s.onload = () => resolve(); s.onerror = () => reject(new Error('Could not load the payment window. Check your internet and try again.'))
    document.body.appendChild(s)
  })
}

type Props = { token: string; businessId: string; name: string; renew: boolean; onPaid: (paidUntil: string) => void; onError: (m: string) => void; heading?: string }

/** Lets the owner pay the yearly fee online. The shop goes live only after the server has checked the payment with the provider. */
export default function PayButton({ token, businessId, name, renew, onPaid, onError, heading }: Props) {
  const [quote, setQuote] = useState<PaymentQuote | null>(null)
  const [busy, setBusy] = useState(false)
  const [demoOrder, setDemoOrder] = useState('')
  const [paidUntil, setPaidUntil] = useState('')

  useEffect(() => { api.paymentQuote(token, businessId).then(setQuote).catch(() => setQuote(null)) }, [token, businessId, paidUntil])
  if (!quote) return null
  if (!quote.enabled) return <span className="muted">Online payment is not switched on yet.</span>

  async function confirm(orderId: string) {
    try {
      const { paidUntil } = await api.confirmOnlinePayment(token, businessId, orderId)
      setPaidUntil(paidUntil); onPaid(paidUntil)
    }
    catch (e) { onError((e as Error).message) }
    finally { setBusy(false); setDemoOrder('') }
  }

  async function pay() {
    onError(''); setBusy(true)
    try {
      const order = await api.startOnlinePayment(token, businessId)
      if (order.provider === 'simulated') { setDemoOrder(order.orderId); setBusy(false); return }   // development only
      await loadCheckout()
      const box = new window.Razorpay!({
        key: order.keyId, amount: order.amountPaise, currency: order.currency, order_id: order.orderId,
        name: 'OnBazr', description: `Yearly listing for ${order.businessName}`,
        handler: () => { void confirm(order.orderId) },
        modal: { ondismiss: () => setBusy(false) },
      })
      box.on('payment.failed', () => { setBusy(false); onError('The payment did not go through. You were not charged, or the bank will refund it. Please try again.') })
      box.open()
    } catch (e) { onError((e as Error).message); setBusy(false) }
  }

  // A short pause so the demo feels like a real gateway.
  async function payDemo() {
    setBusy(true)
    await new Promise(r => setTimeout(r, 1500))
    await confirm(demoOrder)
  }

  const total = rupees(quote.totalPaise)
  return (
    <>
    {heading && <h3>{heading}</h3>}
    {quote.renewFrom ? <span className="muted paid-note">Paid for this year. Renewal opens on {new Date(quote.renewFrom).toLocaleDateString('en-IN', { day: 'numeric', month: 'long', year: 'numeric' })}.</span> :
    <button type="button" className="btn pay" disabled={busy} onClick={pay}
      title={`${rupees(quote.basePaise)} + GST ${rupees(quote.gstPaise)}`}>
      {busy ? 'Please wait…' : `${renew ? 'Renew' : 'Pay'} ${rupees(quote.totalPaise)} (incl. GST) for ${name}`}
    </button>}
    {demoOrder && <DemoCheckout amount={total} shop={name} busy={busy} onPay={payDemo} onClose={() => setDemoOrder('')} />}
    {paidUntil && <PaymentSuccess amount={total} paidUntil={paidUntil} onClose={() => setPaidUntil('')} />}
    </>
  )
}
