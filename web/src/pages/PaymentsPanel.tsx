import { useEffect, useState } from 'react'
import { api, type PaymentSummary } from '../api'

const rupees = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN', { minimumFractionDigits: 2 })

/** What the shop has paid OnBazr, with a printable invoice for each payment. */
export default function PaymentsPanel({ token, businessId }: { token: string; businessId: string }) {
  const [list, setList] = useState<PaymentSummary[] | null>(null)
  const [error, setError] = useState('')
  const [busyId, setBusyId] = useState('')

  useEffect(() => { api.payments(token, businessId).then(setList).catch(e => setError((e as Error).message)) }, [token, businessId])

  async function open(p: PaymentSummary) {
    setError(''); setBusyId(p.id)
    try {
      const html = await api.invoiceHtml(token, businessId, p.id)
      const url = URL.createObjectURL(new Blob([html], { type: 'text/html' }))
      window.open(url, '_blank', 'noopener')
      setTimeout(() => URL.revokeObjectURL(url), 60_000)
    } catch (e) { setError((e as Error).message) } finally { setBusyId('') }
  }

  return (
    <div>
      <p className="muted">Each yearly payment to OnBazr, with an invoice you can print or save as a PDF.</p>
      {error && <p className="error" role="alert">{error}</p>}
      {list && list.length === 0 && <p className="muted">No payments yet. An invoice appears here after your first payment.</p>}
      <ul className="rows">
        {list?.map(p => (
          <li key={p.id} className="row">
            <div>
              <strong>{rupees(p.totalPaise)}</strong>
              <span className="muted"> &middot; {new Date(p.paidAt).toLocaleDateString()} &middot; {p.invoiceNumber}</span>
              <div className="muted">{rupees(p.basePaise)} + GST {p.gstPercent}% {rupees(p.gstPaise)} &middot; {p.method}</div>
            </div>
            <div><button type="button" className="btn secondary" disabled={busyId === p.id} onClick={() => open(p)}>View invoice</button></div>
          </li>
        ))}
      </ul>
    </div>
  )
}
