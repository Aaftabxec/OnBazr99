import { useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { api } from '../api'
import { useAuth } from '../auth'

export default function Login() {
  const [creating, setCreating] = useState(false)
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [again, setAgain] = useState('')
  const [show, setShow] = useState(false)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const { signIn } = useAuth()
  const nav = useNavigate()
  // Someone sent here from "List my business" goes back to that form after signing in.
  const from = (useLocation().state as { from?: string } | null)?.from === '/admin/request' ? '/admin/request' : '/admin'

  function switchTo(next: boolean) { setCreating(next); setError(''); setPassword(''); setAgain('') }

  async function submit(e: FormEvent) {
    e.preventDefault(); setError('')
    if (creating && password !== again) { setError('The two passwords do not match.'); return }
    setBusy(true)
    try {
      if (creating) { signIn(await api.signUp(name, email, password)); nav(from) }
      else { signIn(await api.login(email, password)); nav(from) }
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <form className="panel narrow" onSubmit={submit}>
      <button type="button" className="btn back" onClick={() => nav('/')}>&larr; Back to home</button>
      <Link to="/" className="brand" style={{ marginBottom: 12 }}><img src="/favicon.svg" alt="" />OnBazr</Link>
      <h2>{creating ? 'Create an account' : 'Sign in'}</h2>
      {creating && <label>Name<input required maxLength={120} autoComplete="name" value={name} onChange={e => setName(e.target.value)} /></label>}
      <label>Email<input type="email" required autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} /></label>
      <label>Password{creating && ' (8 or more characters)'}
        <input type={show ? 'text' : 'password'} required minLength={creating ? 8 : undefined} maxLength={128}
          autoComplete={creating ? 'new-password' : 'current-password'} value={password} onChange={e => setPassword(e.target.value)} />
      </label>
      {creating && (
        <label>Confirm password
          <input type={show ? 'text' : 'password'} required autoComplete="new-password" value={again} onChange={e => setAgain(e.target.value)} />
        </label>
      )}
      <label className="inline"><input type="checkbox" checked={show} onChange={e => setShow(e.target.checked)} /> Show password</label>
      {error && <p className="error" role="alert">{error}</p>}
      <button className="btn" disabled={busy}>{creating ? 'Create account' : 'Sign in'}</button>
      <button type="button" className="btn secondary" onClick={() => nav('/')}>Cancel</button>
      <p className="muted switch">
        {creating ? 'Already have an account? ' : 'New here? '}
        <button type="button" className="link" onClick={() => switchTo(!creating)}>{creating ? 'Sign in' : 'Create an account'}</button>
      </p>
    </form>
  )
}
