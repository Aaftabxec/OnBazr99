import { useEffect, useState, type FormEvent } from 'react'
import { api, type Team } from '../api'
import ConfirmDialog, { type Ask } from '../ConfirmDialog'

export default function TeamForm({ token, id }: { token: string; id: string }) {
  const [team, setTeam] = useState<Team | null>(null)
  const [email, setEmail] = useState('')
  const [name, setName] = useState('')
  const [password, setPassword] = useState('')
  const [msg, setMsg] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [ask, setAsk] = useState<Ask | null>(null)   // the question window, when one is open

  useEffect(() => { api.getTeam(token, id).then(setTeam).catch(e => setError(e.message)) }, [token, id])

  async function add(e: FormEvent) {
    e.preventDefault(); setError(''); setMsg(''); setBusy(true)
    try {
      const updated = await api.addTeamMember(token, id, email, name, password)
      setTeam(updated)
      if (updated.notice) setError(updated.notice)
      else setMsg(`${email.trim()} can now sign in with their email and password.`)
      setEmail(''); setName(''); setPassword('')
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  async function doRemove(userId: string) {
    setError(''); setMsg(''); setBusy(true)
    try { setTeam(await api.removeTeamMember(token, id, userId)); setMsg('Login removed.') }
    catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  function remove(userId: string, who: string) {
    setAsk({
      title: 'Remove this login?',
      message: `${who} will no longer be able to manage this shop.`,
      confirmLabel: 'Remove login', danger: true,
      onConfirm: () => { void doRemove(userId) },
    })
  }

  if (!team && !error) return <p>Loading...</p>
  const used = team ? team.members.length : 0
  return (
    <div>
      {ask && <ConfirmDialog ask={ask} onCancel={() => setAsk(null)} />}
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {team && (<>
        <p className="muted">Everyone below signs in with their own email and password. They can edit the listing, keywords and website of this shop.
          Only the owner and the OnBazr team can add or remove logins.</p>
        <ul className="rows">
          {team.members.map(m => (
            <li key={m.userId}>
              <div><strong>{m.displayName}</strong> {m.isOwner && <span className="chip">Owner</span>}<br /><span className="muted">{m.email}</span></div>
              {team.canManage && !m.isOwner &&
                <button type="button" className="link" disabled={busy} onClick={() => remove(m.userId, m.email)}>Remove</button>}
            </li>
          ))}
        </ul>
        {team.canManage && (used < team.maxLogins ? (
          <form onSubmit={add}>
            <h3>Add a login</h3>
            <div className="cols">
              <label>Name<input required value={name} onChange={e => setName(e.target.value)} /></label>
              <label>Email<input required type="email" value={email} onChange={e => setEmail(e.target.value)} /></label>
              <label>Password (8 or more characters)
                <input type="password" minLength={8} maxLength={128} autoComplete="new-password" value={password} onChange={e => setPassword(e.target.value)} />
              </label>
            </div>
            <p className="muted">Give a new person a password and tell them. If they already have a login, leave it empty and they keep their own.</p>
            <p className="muted">{used} of {team.maxLogins} logins used, including the owner.</p>
            <button className="btn" disabled={busy}>Add login</button>
          </form>
        ) : <p className="muted">This shop has reached the limit of {team.maxLogins} logins, including the owner. Remove a login to add another.</p>)}
      </>)}
    </div>
  )
}
