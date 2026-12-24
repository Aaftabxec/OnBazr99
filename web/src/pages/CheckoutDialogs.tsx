import { useEffect, useRef, useState, type ReactNode } from 'react'
import PlanStatus from './PlanStatus'

function Modal({ label, onClose, children }: { label: string; onClose: () => void; children: ReactNode }) {
  const ref = useRef<HTMLDialogElement>(null)
  useEffect(() => { const d = ref.current; if (d && !d.open) d.showModal() }, [])
  return (
    <dialog ref={ref} className="checkout" aria-label={label} onCancel={e => { e.preventDefault(); onClose() }}>
      {children}
    </dialog>
  )
}

const METHODS = ['UPI', 'Card', 'Net banking', 'Wallet']

type DemoProps = { amount: string; shop: string; busy: boolean; onPay: () => void; onClose: () => void }

/** Stands in for the Razorpay window while the server runs the simulated gateway. It asks for no payment details. */
export function DemoCheckout({ amount, shop, busy, onPay, onClose }: DemoProps) {
  const [method, setMethod] = useState(METHODS[0])
  return (
    <Modal label="Demo payment" onClose={() => { if (!busy) onClose() }}>
      <header className="checkout-head">
        <div><strong>Razorpay</strong> <span className="checkout-tag">Demo</span><p>OnBazr &middot; {shop}</p></div>
        <button type="button" className="checkout-x" aria-label="Close" disabled={busy} onClick={onClose}>&times;</button>
      </header>
      <div className="checkout-body">
        <p className="checkout-amount">{amount}</p>
        <fieldset disabled={busy}>
          <legend>Pay using</legend>
          {METHODS.map(m => (
            <label key={m} className={'checkout-method' + (method === m ? ' on' : '')}>
              <input type="radio" name="method" checked={method === m} onChange={() => setMethod(m)} /> {m}
            </label>
          ))}
        </fieldset>
        <button type="button" className="checkout-pay" disabled={busy} onClick={onPay}>
          {busy ? <><span className="spinner" aria-hidden="true" /> Processing&hellip;</> : `Pay ${amount}`}
        </button>
        <p className="muted">Test mode: no money is taken.</p>
      </div>
    </Modal>
  )
}

export function PaymentSuccess({ amount, paidUntil, onClose }: { amount: string; paidUntil: string; onClose: () => void }) {
  return (
    <Modal label="Payment successful" onClose={onClose}>
      <div className="success">
        <div className="confetti" aria-hidden="true">{Array.from({ length: 36 }, (_, i) => <i key={i} style={{
          left: `${(i * 37) % 100}%`, animationDelay: `${(i % 9) * 0.12}s`,
          background: ['#0b6b5c', '#ffd27a', '#e5484d', '#3b82f6', '#8b5cf6'][i % 5],
        }} />)}</div>
        <svg className="tick" viewBox="0 0 52 52" aria-hidden="true">
          <circle cx="26" cy="26" r="24" /><path d="M15 27l7 7 15-16" />
        </svg>
        <h3 role="status">Payment successful!</h3>
        <p>{amount} paid. Your website is now live.</p>
        <PlanStatus paidUntil={paidUntil} />
        <p className="muted">Renew on or before the due date to keep your website public.</p>
        <button type="button" className="btn" onClick={onClose}>Done</button>
      </div>
    </Modal>
  )
}
