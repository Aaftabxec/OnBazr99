import { useEffect, useRef, useState, type ReactNode } from 'react'
import { api, type Listing, type Managed, type PaymentSummary, type Team } from '../api'
import { dayText, oneYearBefore } from '../dates'
import ContactBusiness from './ContactBusiness'

const money = (paise: number) => 'Rs ' + (paise / 100).toLocaleString('en-IN')

function Row({ label, children }: { label: string; children: ReactNode }) {
  return <><dt>{label}</dt><dd>{children}</dd></>
}

/** Everything OnBazr holds about one business, shown in a window over the table. Read only. */
export default function BusinessDetails({ token, business: b, status, onClose }: {
  token: string; business: Managed; status: string; onClose: () => void
}) {
  const [listing, setListing] = useState<Listing | null>(null)
  const [team, setTeam] = useState<Team | null>(null)
  const [payments, setPayments] = useState<PaymentSummary[] | null>(null)
  const [category, setCategory] = useState('')
  const [loading, setLoading] = useState(true)
  const closeRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    Promise.allSettled([
      api.getListing(token, b.id).then(setListing),
      api.getTeam(token, b.id).then(setTeam),
      api.payments(token, b.id).then(setPayments),
      api.categories().then(all => setCategory(all.find(c => c.slug === b.categorySlug)?.name ?? b.categorySlug)),
    ]).then(() => setLoading(false))
  }, [token, b.id, b.categorySlug])

  useEffect(() => {
    closeRef.current?.focus()
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    document.addEventListener('keydown', onKey)
    const scroll = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = scroll }
  }, [onClose])

  const price = listing?.priceFrom != null ? `From Rs ${listing.priceFrom}${listing.priceTo != null ? ` to Rs ${listing.priceTo}` : ''}` : ''
  const missing = <span className="muted">{loading ? 'Loading...' : 'Not available'}</span>

  return (
    <div className="modal-back" onMouseDown={e => { if (e.target === e.currentTarget) onClose() }}>
      <div className="modal biz-details" role="dialog" aria-modal="true" aria-labelledby="biz-details-title">
        <header>
          <div><h3 id="biz-details-title">{b.name}</h3><p>{listing?.tagline || b.subdomain}</p></div>
          <button type="button" ref={closeRef} onClick={onClose} aria-label="Close">&times;</button>
        </header>

        <ContactBusiness token={token} id={b.id} owner={team?.members.find(m => m.isOwner)?.email} loading={loading} />

        <h4>Business</h4>
        <dl>
          <Row label="Status">{status}</Row>
          <Row label="Category">{category || missing}</Row>
          <Row label="Area">{listing ? listing.area || 'Not set' : missing}</Row>
          <Row label="Web name">{b.subdomain}</Row>
          <Row label="Website">{b.siteSource === 'External' ? 'Listing only' : `Site from ${b.siteSource.toLowerCase()}`}</Row>
          {listing && listing.keywords.length > 0 && <Row label="Keywords">{listing.keywords.join(', ')}</Row>}
          {listing && listing.paymentOptions.length > 0 && <Row label="Accepts">{listing.paymentOptions.join(', ')}</Row>}
          {price && <Row label="Price range">{price}</Row>}
        </dl>

        <h4>Plan and payments</h4>
        <dl>
          <Row label="Paid on">{b.paidUntil ? dayText(b.paidOn ?? oneYearBefore(b.paidUntil)) : 'Not paid yet'}</Row>
          <Row label="Next due">{b.paidUntil ? dayText(b.paidUntil) : 'Not paid yet'}</Row>
        </dl>
        {!payments ? <p>{missing}</p> : payments.length === 0 ? <p className="muted">No payment records.</p> : (
          <ul>{payments.map(p => <li key={p.id}><span>{p.invoiceNumber}<small>{dayText(p.paidAt)} &middot; {p.method}</small></span><strong>{money(p.totalPaise)}</strong></li>)}</ul>
        )}

        <h4>Logins</h4>
        {!team ? <p>{missing}</p> : team.members.length === 0 ? <p className="muted">No login has been added for this business.</p> : (
          <ul>{team.members.map(m => <li key={m.userId}><span>{m.displayName}<small>{m.email}</small></span>{m.isOwner && <strong>Owner</strong>}</li>)}</ul>
        )}
      </div>
    </div>
  )
}
