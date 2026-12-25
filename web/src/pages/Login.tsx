import { useState, type FormEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { api } from '../api'
import { useAuth } from '../auth'

export default function Login() {
  const [creating, setCreating] = useState(false)
  const [codeSent, setCodeSent] = useState(false)
  const [name, setName] = useState('')
  const [email, setEmail] = useState('')
  const [code, setCode] = useState('')
  const [error, setError] = useState('')
  const [note, setNote] = useState('')
  const [busy, setBusy] = useState(false)
  const { signIn } = useAuth()
  const nav = useNavigate()
  // Someone sent here from "List my business" goes back to that form after signing in.
  const from = (useLocation().state as { from?: string } | null)?.from === '/admin/request' ? '/admin/request' : '/admin'

  function reset() { setError(''); setNote(''); setCode(''); setCodeSent(false) }
  function switchTo(next: boolean) { setCreating(next); reset() }

  async function sendCode() {
    setError(''); setNote(''); setBusy(true)
    try {
      if (creating) await api.requestSignUpCode(name, email)
      else await api.requestCode(email)
      setCodeSent(true); setCode('')
      setNote(creating
        ? `We sent a 6-digit code to ${email}. It works for 10 minutes.`
        : `If ${email} has an account, a 6-digit code is on its way. It works for 10 minutes.`)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  async function submit(e: FormEvent) {
    e.preventDefault(); setError('')
    if (!codeSent) { await sendCode(); return }
    setBusy(true)
    try {
      const session = creating ? await api.verifySignUpCode(name, email, code) : await api.verifyCode(email, code)
      signIn(session); nav(from)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  const action = codeSent ? (creating ? 'Verify and create account' : 'Sign in') : 'Login with email address'

  return (
    <div className="auth">
      <div className="auth-card">
        <aside className="auth-side">
          <Link to="/" className="auth-logo"><img src="/favicon.svg" alt="" />OnBazr</Link>
          <div>
            <h1>Local businesses in Belagavi, in one place.</h1>
            <ul>
              <li>Find shops near you</li>
              <li>Order from a shop&rsquo;s own website</li>
              <li>List your business and manage it here</li>
            </ul>
          </div>
        </aside>

        <form className="auth-form" onSubmit={submit}>
          <Link to="/" className="auth-logo small"><img src="/favicon.svg" alt="" />OnBazr</Link>
          <h2>{codeSent ? 'Check your email' : creating ? 'Create your account' : 'Welcome back'}</h2>
          <p className="auth-lead">{codeSent ? 'Enter the 6-digit code to continue.' : creating ? 'Enter your name and email. We will email you a code.' : 'Login with your email address.'}</p>

          {creating && !codeSent && <label>Full name<input required maxLength={120} autoComplete="name" placeholder="Your name" value={name} onChange={e => setName(e.target.value)} /></label>}
          <label>Email address<input type="email" required autoComplete="username" placeholder="you@example.com" readOnly={codeSent} value={email} onChange={e => setEmail(e.target.value)} /></label>

          {codeSent && (
            <label>6-digit code
              <input className="auth-code" required inputMode="numeric" autoComplete="one-time-code" pattern="[0-9 ]{6,7}" maxLength={7} autoFocus
                placeholder="000000" value={code} onChange={e => setCode(e.target.value)} />
            </label>
          )}

          {note && <p className="auth-note" role="status">{note}</p>}
          {error && <p className="error" role="alert">{error}</p>}
          <button className="btn" disabled={busy}>{busy ? 'Please wait…' : action}</button>
          {codeSent && (
            <p className="muted resend">
              Did not get it? <button type="button" className="link" disabled={busy} onClick={sendCode}>Send a new code</button>
              {' · '}
              <button type="button" className="link" onClick={() => { setCodeSent(false); setCode(''); setNote(''); setError('') }}>Change email</button>
            </p>
          )}
          <p className="muted swap">
            {creating ? 'Already have an account? ' : 'New to OnBazr? '}
            <button type="button" className="link" onClick={() => switchTo(!creating)}>{creating ? 'Sign in' : 'Create an account'}</button>
          </p>
          <Link to="/" className="auth-back">&larr; Back to OnBazr</Link>
        </form>
      </div>
    </div>
  )
}
