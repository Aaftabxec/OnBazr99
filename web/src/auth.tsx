import { createContext, useContext, useState, type ReactNode } from 'react'
import type { Session } from './api'

type Ctx = { session: Session | null; signIn: (s: Session) => void; signOut: () => void }
const AuthContext = createContext<Ctx>({ session: null, signIn: () => {}, signOut: () => {} })
const KEY = 'onbazr.session'

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(() => {
    try { return JSON.parse(sessionStorage.getItem(KEY) ?? 'null') } catch { return null }
  })
  const signIn = (s: Session) => { sessionStorage.setItem(KEY, JSON.stringify(s)); setSession(s) }
  const signOut = () => { sessionStorage.removeItem(KEY); setSession(null) }
  return <AuthContext.Provider value={{ session, signIn, signOut }}>{children}</AuthContext.Provider>
}

export const useAuth = () => useContext(AuthContext)
