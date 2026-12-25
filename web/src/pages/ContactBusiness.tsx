import { useEffect, useState, type FormEvent } from 'react'
import { api, type CallEntry } from '../api'

const when = (iso: string) => new Date(iso).toLocaleString('en-IN', { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })

/** OnBazr staff email the owner, call the business and keep a note of each call. */
export default function ContactBusiness({ token, id, owner, loading }: { token: string; id: string; owner?: string; loading: boolean }) {
  const [subject, setSubject] = useState('')
  const [message, setMessage] = useState('')
  const [mailNote, setMailNote] = useState('')
  const [calls, setCalls] = useState<CallEntry[] | null>(null)
  const [phone, setPhone] = useState('')
  const [remark, setRemark] = useState('')
  const [callNote, setCallNote] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    api.calls(token, id)
      .then(list => { setCalls(list); setPhone(p => p || (list.find(c => c.phone)?.phone ?? '')) })
      .catch(e => setCallNote((e as Error).message))
  }, [token, id])

  const run = async (note: (text: string) => void, work: () => Promise<void>) => {
    setBusy(true); note('')
    try { await work() } catch (e) { note((e as Error).message) }
    setBusy(false)
  }

  const send = (e: FormEvent) => {
    e.preventDefault()
    run(setMailNote, async () => {
      const r = await api.sendNotification(token, id, subject, message)
      setMailNote(r.delivered ? `Email sent to ${r.sentTo}.` : `Not delivered: email is not set up on this server, so it was only written to the log.`)
      if (r.delivered) { setSubject(''); setMessage('') }
    })
  }

  const save = (e: FormEvent) => {
    e.preventDefault()
    run(setCallNote, async () => {
      const entry = await api.addCall(token, id, phone, remark)
      setCalls(list => [entry, ...(list ?? [])])
      setRemark('')
      setCallNote('Call saved.')
    })
  }

  return (
    <>
      <h4>Email notification</h4>
      {!owner ? <p className="muted">{loading ? 'Loading...' : 'No owner login, so there is no email address to send to. Add one under Manage website.'}</p> : (
        <form onSubmit={send}>
          <input value={subject} onChange={e => setSubject(e.target.value)} placeholder="Subject" aria-label="Email subject" maxLength={120} required />
          <textarea value={message} onChange={e => setMessage(e.target.value)} placeholder={`Message to ${owner}`} aria-label="Email message" maxLength={2000} required />
          <button className="btn" disabled={busy}>Send email</button>
        </form>
      )}
      {mailNote && <p role="status">{mailNote}</p>}

      <h4>Calls</h4>
      <form onSubmit={save}>
        <div className="contact-row">
          <input type="tel" value={phone} onChange={e => setPhone(e.target.value)} placeholder="Phone number" aria-label="Phone number" maxLength={20} />
          {/\d{5}/.test(phone.replace(/[ -]/g, '')) && <a className="btn secondary" href={`tel:${phone.replace(/[ -]/g, '')}`}>Place call</a>}
        </div>
        <textarea value={remark} onChange={e => setRemark(e.target.value)} placeholder="Remark: what was said on the call" aria-label="Call remark" maxLength={1000} required />
        <button className="btn" disabled={busy}>Save call</button>
      </form>
      {callNote && <p role="status">{callNote}</p>}
      {calls && calls.length === 0 && <p className="muted">No calls recorded yet.</p>}
      {calls && calls.length > 0 && (
        <ul className="call-log">{calls.map(c => (
          <li key={c.id}>
            <small>Called by <b>{c.calledBy}</b> &middot; Called on {when(c.calledOn)}{c.phone && <> &middot; {c.phone}</>}</small>
            <p>{c.remark}</p>
          </li>
        ))}</ul>
      )}
    </>
  )
}
