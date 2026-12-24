import { useState } from 'react'

/** The paid period of a shop. The site stays public until paidUntil, so that date is also the renewal due date. */
export default function PlanStatus({ paidUntil }: { paidUntil: string }) {
  const until = new Date(paidUntil)
  const [now] = useState(() => Date.now())
  const left = until.getTime() - now
  const days = Math.max(0, Math.ceil(left / 86_400_000))
  const date = until.toLocaleString('en-IN', { day: 'numeric', month: 'long', year: 'numeric', hour: 'numeric', minute: '2-digit', hour12: true })
  const state = left <= 0 ? 'over' : days <= 30 ? 'soon' : ''
  return (
    <dl className={`plan ${state}`}>
      <div><dt>Plan</dt><dd>1 year per payment</dd></div>
      <div><dt>Time left</dt><dd>{left <= 0 ? 'Expired' : `${days} ${days === 1 ? 'day' : 'days'}`}</dd></div>
      <div><dt>{left <= 0 ? 'Was due on' : 'Renewal due date'}</dt><dd>{date}</dd></div>
    </dl>
  )
}
