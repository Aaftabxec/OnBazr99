import { useEffect, useState, type ReactNode } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { api, type Managed } from './api'
import { useAuth } from './auth'

const ICONS: Record<string, string[]> = {
  requests: ['M22 12h-6l-2 3h-4l-2-3H2', 'M5.45 5.11 2 12v6a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2v-6l-3.45-6.89A2 2 0 0 0 16.76 4H7.24a2 2 0 0 0-1.79 1.11z'],
  deals: ['M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z', 'M7 7h.01'],
  businesses: ['M3 9h18l-1.5-5h-15z', 'M5 9v11h14V9', 'M9 20v-6h6v6'],
  staff: ['M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2', 'M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8z', 'M23 21v-2a4 4 0 0 0-3-3.87', 'M16 3.13a4 4 0 0 1 0 7.75'],
  add: ['M12 5v14', 'M5 12h14'],
  orders: ['M6 2 3 6v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2V6l-3-4z', 'M3 6h18', 'M16 10a4 4 0 0 1-8 0'],
  globe: ['M12 22a10 10 0 1 0 0-20 10 10 0 0 0 0 20z', 'M2 12h20', 'M12 2a15.3 15.3 0 0 1 4 10 15.3 15.3 0 0 1-4 10 15.3 15.3 0 0 1-4-10 15.3 15.3 0 0 1 4-10z'],
}
function SideIcon({ name }: { name: keyof typeof ICONS }) {
  return <svg className="side-ico" viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    {ICONS[name].map(d => <path key={d} d={d} />)}</svg>
}

type Item = { to: string; icon: keyof typeof ICONS; label: string; on: boolean; count?: number }
function NavLink({ to, icon, label, on, count }: Item) {
  return (
    <Link to={to} className={on ? 'on' : ''} aria-current={on ? 'page' : undefined}>
      <SideIcon name={icon} /><span className="side-text">{label}</span>{count !== undefined && <span className="side-count">{count}</span>}
    </Link>
  )
}

/**
 * The signed-in layout, used instead of the public header and footer. It has two looks:
 * the OnBazr admin and manager one (dark pane, whole directory) and the business owner one (green pane, own shops only).
 */
export default function WorkspaceLayout({ children }: { children: ReactNode }) {
  const { session, signOut } = useAuth()
  const { pathname, search } = useLocation()
  const [shops, setShops] = useState<Managed[] | null>(null)
  useEffect(() => {   // refreshed on every move, so the count and shop names stay right after changes
    if (session) api.myBusinesses(session.token).then(setShops).catch(() => {})
  }, [session, pathname, search])
  if (!session) return <>{children}</>

  const params = new URLSearchParams(search)
  const staff = session.role !== 'Owner'
  const isAdmin = session.role === 'Admin'
  const onAdminHome = pathname === '/admin'

  let nav: ReactNode
  if (staff) {
    const tab = params.get('tab')
    nav = <>
      <NavLink to="/admin" icon="requests" label="Requests" on={onAdminHome && tab !== 'businesses' && tab !== 'deals'} />
      {isAdmin && <NavLink to="/admin?tab=deals" icon="deals" label="Deals / Offers" on={onAdminHome && tab === 'deals'} />}
      <NavLink to="/admin?tab=businesses" icon="businesses" label="Businesses" count={shops?.length}
        on={(onAdminHome && tab === 'businesses') || pathname.startsWith('/manage/')} />
      <div className="side-label">Manage</div>
      {isAdmin && <NavLink to="/admin/staff" icon="staff" label="Staff" on={pathname === '/admin/staff'} />}
      <NavLink to="/admin/new" icon="add" label="Add a business" on={pathname === '/admin/new'} />
    </>
  } else {
    const has = !!shops && shops.length > 0
    const manage = params.get('view') === 'manage' || (shops !== null && shops.length === 0)
    nav = <>
      {has && <NavLink to="/admin" icon="orders" label="Orders" on={onAdminHome && !manage} />}
      <NavLink to="/admin?view=manage" icon="businesses" label="Manage business" on={onAdminHome && manage} />
      {has && <div className="side-label">My websites</div>}
      {shops?.map(s => <NavLink key={s.id} to={`/manage/${s.id}`} icon="globe" label={s.name} on={pathname === `/manage/${s.id}`} />)}
      <div className="side-label">More</div>
      <NavLink to="/admin/request" icon="add" label="Request a listing" on={pathname === '/admin/request'} />
    </>
  }

  const brandName = staff ? 'OnBazr' : (shops && shops.length === 1 ? shops[0].name : 'My business')
  const brandRole = staff ? (isAdmin ? 'Admin' : 'Manager') : 'Business owner'

  return (
    <div className={`ws ${staff ? 'ws-admin' : 'ws-biz'}`}>
      <aside className="ws-side">
        <Link to="/" className="side-brand" title="Go to the OnBazr website">
          <img src="/favicon.svg" alt="" /><div><strong>{brandName}</strong><span>{brandRole}</span></div>
        </Link>
        <nav className="side-nav" aria-label="Dashboard sections">{nav}</nav>
      </aside>
      <div className="ws-main">
        <header className="ws-top">
          <span className="ws-chip">{staff ? 'OnBazr admin' : 'Business dashboard'}</span>
          <div className="ws-top-right">
            <Link to="/" className="ws-link">View OnBazr</Link>
            <span className="ws-user" title={session.email}>{session.email}</span>
            <button type="button" className="pill" onClick={signOut}>Sign out</button>
          </div>
        </header>
        <div className="ws-content">{children}</div>
      </div>
    </div>
  )
}
