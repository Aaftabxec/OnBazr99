import { useEffect, useRef, type ReactNode } from 'react'
import { dayText, oneYearAfter } from '../dates'

const rupees = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN')

type Props = {
  businessName: string
  /** The moment the owner pressed Pay. This is the payment date, and the year is counted from it. */
  paymentDate: Date
  basePaise: number
  gstPaise: number
  totalPaise: number
  busy?: boolean
  onCancel: () => void
  onConfirm: () => void
  /** Room for payment options (UPI, card, net banking and so on) to be added later. Shown above the buttons. */
  children?: ReactNode
}

/** A pop-up window that shows the payment date, the price and the next due date before the owner pays. */
export default function PayDialog({ businessName, paymentDate, basePaise, gstPaise, totalPaise, busy, onCancel, onConfirm, children }: Props) {
  const confirmRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    confirmRef.current?.focus()
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape' && !busy) onCancel() }
    document.addEventListener('keydown', onKey)
    const scroll = document.body.style.overflow
    document.body.style.overflow = 'hidden'   // the page behind does not scroll while the window is open
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = scroll }
  }, [busy, onCancel])

  return (
    <div className="modal-back" onMouseDown={e => { if (e.target === e.currentTarget && !busy) onCancel() }}>
      <div className="modal" role="dialog" aria-modal="true" aria-labelledby="pay-title">
        <h3 id="pay-title">Pay for {businessName}</h3>

        <dl className="pay-facts">
          <div><dt>Payment date</dt><dd>{dayText(paymentDate)}</dd></div>
          <div><dt>Valid for</dt><dd>One year</dd></div>
          <div><dt>Next payment due</dt><dd>{dayText(oneYearAfter(paymentDate))}</dd></div>
        </dl>

        <dl className="pay-facts pay-amount">
          <div><dt>Yearly fee</dt><dd>{rupees(basePaise)}</dd></div>
          <div><dt>GST</dt><dd>{rupees(gstPaise)}</dd></div>
          <div className="pay-total"><dt>Total</dt><dd>{rupees(totalPaise)}</dd></div>
        </dl>

        {children && <div className="pay-options">{children}</div>}

        <div className="modal-actions">
          <button type="button" className="btn secondary" onClick={onCancel} disabled={busy}>Cancel</button>
          <button type="button" className="btn pay" ref={confirmRef} onClick={onConfirm} disabled={busy}>
            {busy ? 'Please wait…' : `Pay ${rupees(totalPaise)}`}
          </button>
        </div>
      </div>
    </div>
  )
}
