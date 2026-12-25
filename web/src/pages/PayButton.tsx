import { useEffect, useState } from 'react'
import { api, type PaymentQuote } from '../api'
import { whenText } from '../dates'
import PayDialog from './PayDialog'

declare global { interface Window { Razorpay?: new (o: Record<string, unknown>) => { open: () => void; on: (e: string, f: () => void) => void } } }

const rupees = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN')

function loadCheckout(): Promise<void> {
  if (window.Razorpay) return Promise.resolve()
  return new Promise((resolve, reject) => {
    const s = document.createElement('script')
    s.src = 'https://checkout.razorpay.com/v1/checkout.js'
    s.onload = () => resolve(); s.onerror = () => reject(new Error('Could not load the payment window. Check your internet and try again.'))
    document.body.appendChild(s)
  })
}

type Props = { token: string; businessId: string; name: string; renew: boolean; paidUntil: string | null; now: number; onPaid: (paidUntil: string) => void; onError: (m: string) => void }

/** Lets the owner pay the yearly fee online. The shop goes live only after the server has checked the payment with the provider. */
export default function PayButton({ token, businessId, name, renew, paidUntil, now, onPaid, onError }: Props) {
  const [quote, setQuote] = useState<PaymentQuote | null>(null)
  const [busy, setBusy] = useState(false)
  const [dialogDate, setDialogDate] = useState<Date | null>(null)   // set when the pop-up is open: the moment Pay was pressed

  useEffect(() => { api.paymentQuote(token, businessId).then(setQuote).catch(() => setQuote(null)) }, [token, businessId])
  // A paid year is paid once: the button comes back at the exact due time.
  if (paidUntil && new Date(paidUntil).getTime() > now) {
    return <button className="btn paid" disabled title="Already paid. You can renew when the due time arrives.">&#10003; Paid &middot; renewal opens {whenText(paidUntil)}</button>
  }
  if (!quote) return null
  if (!quote.enabled) return <span className="muted">Online payment is not switched on yet.</span>

  async function confirm(orderId: string) {
    try { onPaid((await api.confirmOnlinePayment(token, businessId, orderId)).paidUntil) }
    catch (e) { onError((e as Error).message) }
    finally { setBusy(false) }
  }

  async function pay() {
    setDialogDate(null)   // close the pop-up; the payment window or the confirmation takes over
    onError(''); setBusy(true)
    try {
      const order = await api.startOnlinePayment(token, businessId)
      if (order.provider === 'simulated') { await confirm(order.orderId); return }   // development only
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

  return (
    <>
      <button className="btn pay" disabled={busy} onClick={() => setDialogDate(new Date())}
        title={`${rupees(quote.basePaise)} + GST ${rupees(quote.gstPaise)}`}>
        {busy ? 'Please wait…' : `${renew ? 'Renew' : 'Pay'} ${rupees(quote.totalPaise)} (incl. GST) for ${name}`}
      </button>
      {dialogDate && (
        <PayDialog businessName={name} paymentDate={dialogDate}
          basePaise={quote.basePaise} gstPaise={quote.gstPaise} totalPaise={quote.totalPaise}
          onCancel={() => setDialogDate(null)} onConfirm={pay} />
      )}
    </>
  )
}
