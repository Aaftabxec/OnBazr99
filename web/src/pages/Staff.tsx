import { useEffect, useState, type FormEvent } from 'react'
import { Link, Navigate } from 'react-router-dom'
import { api, type Staff as Person, type StaffList } from '../api'
import { useAuth } from '../auth'

export default function Staff() {
  const { session } = useAuth()
  const [list, setList] = useState<StaffList | null>(null)
  const [email, setEmail] = useState('')
  const [name, setName] = useState('')
  const [role, setRole] = useState('Manager')
  const [password, setPassword] = useState('')
  const [pwEmail, setPwEmail] = useState('')
  const [pwNew, setPwNew] = useState('')
  const [msg, setMsg] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const token = session?.role === 'Admin' ? session.token : ''

  useEffect(() => {
    if (token) api.staff(token).then(setList).catch(e => setError(e.message))
  }, [token])

  if (!session) return <Navigate to="/login" replace />
  if (session.role !== 'Admin') return <Navigate to="/admin" replace />

  async function run(action: () => Promise<StaffList>, done: string) {
    setError(''); setMsg(''); setBusy(true)
    try {
      const updated = await action()
      setList(updated); setMsg(updated.notice ? `${done} ${updated.notice}` : done)
      return true
    } catch (err) { setError((err as Error).message); return false } finally { setBusy(false) }
  }

  async function add(e: FormEvent) {
    e.preventDefault()
    if (await run(() => api.addStaff(token, email, name, role, password), `${email.trim()} was added.`)) { setEmail(''); setName(''); setPassword('') }
  }

  async function resetPassword(e: FormEvent) {
    e.preventDefault(); setError(''); setMsg(''); setBusy(true)
    try {
      await api.setPassword(token, pwEmail, pwNew)
      setMsg(`The password for ${pwEmail.trim()} was changed.`); setPwEmail(''); setPwNew('')
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  function change(p: Person, next: Partial<Pick<Person, 'role' | 'isActive'>>, question: string) {
    if (!window.confirm(question)) return
    run(() => api.updateStaff(token, p.id, { name: p.displayName, role: p.role, isActive: p.isActive, ...next }), 'Saved.')
  }

  return (
    <div className="panel">
      <p><Link to="/admin">&larr; Back</Link></p>
      <h2>Staff</h2>
      <p className="muted">Admins and managers can manage every shop. Only admins can manage staff.</p>
      {error && <p className="error" role="alert">{error}</p>}
      {msg && <p className="ok" role="status">{msg}</p>}
      {!list && !error && <p>Loading...</p>}
      {list && (
        <ul className="rows">
          {list.members.map(p => {
            const me = p.email === session.email
            const other = p.role === 'Admin' ? 'Manager' : 'Admin'
            return (
              <li key={p.id}>
                <div>
                  <strong>{p.displayName}</strong> <span className="chip">{p.role}</span>
                  {!p.isActive && <span className="chip">Switched off</span>}
                  <br /><span className="muted">{p.email}{me && ' (you)'}</span>
                </div>
                {!me && <div>
                  <button type="button" className="link" disabled={busy}
                    onClick={() => change(p, { role: other }, `Change ${p.email} to ${other}?`)}>Make {other}</button>{' '}
                  <button type="button" className="link" disabled={busy}
                    onClick={() => change(p, { isActive: !p.isActive }, p.isActive
                      ? `Switch off ${p.email}? They will be signed out at once.`
                      : `Switch ${p.email} back on?`)}>{p.isActive ? 'Switch off' : 'Switch on'}</button>
                </div>}
              </li>
            )
          })}
        </ul>
      )}
      <form onSubmit={add}>
        <h3>Add staff</h3>
        <div className="cols">
          <label>Name<input required maxLength={120} value={name} onChange={e => setName(e.target.value)} /></label>
          <label>Email<input required type="email" value={email} onChange={e => setEmail(e.target.value)} /></label>
          <label>Role
            <select value={role} onChange={e => setRole(e.target.value)}>
              <option value="Manager">Manager</option>
              <option value="Admin">Admin</option>
            </select>
          </label>
          <label>Password (8 or more characters)
            <input type="password" minLength={8} maxLength={128} autoComplete="new-password" value={password} onChange={e => setPassword(e.target.value)} />
          </label>
        </div>
        <p className="muted">A new person needs a password. Tell it to them yourself. If they already have a login, a password here replaces theirs.</p>
        <button className="btn" disabled={busy}>Add staff</button>
      </form>
      <form onSubmit={resetPassword}>
        <h3>Set or reset a password</h3>
        <p className="muted">For any login, for example a shop owner who forgot theirs or an older account that has no password yet.</p>
        <div className="cols">
          <label>Email<input required type="email" value={pwEmail} onChange={e => setPwEmail(e.target.value)} /></label>
          <label>New password (8 or more characters)
            <input required type="password" minLength={8} maxLength={128} autoComplete="new-password" value={pwNew} onChange={e => setPwNew(e.target.value)} />
          </label>
        </div>
        <button className="btn" disabled={busy}>Set password</button>
      </form>
    </div>
  )
}
