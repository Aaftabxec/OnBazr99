const BASE = import.meta.env.VITE_API_URL ?? ''

export type Category = { id: string; slug: string; name: string }
export type Business = {
  id: string; name: string; subdomain: string; categorySlug: string; area: string; tagline: string
  paymentOptions: string[]; priceFrom: number | null; priceTo: number | null; url: string | null
}
export type OrderLine = { name: string; price: string | null; quantity: number }
export type ShopOrder = {
  id: string; reference: string; customerName: string; phone: string; address: string | null; note: string | null
  lines: OrderLine[]; totalPaise: number | null; status: 'New' | 'Confirmed' | 'Completed' | 'Cancelled'; createdAt: string
}
export type PaymentSummary = {
  id: string; invoiceNumber: string; paidAt: string; basePaise: number; gstPercent: number; gstPaise: number; totalPaise: number; method: string
}
export type PaymentQuote = { enabled: boolean; basePaise: number; gstPaise: number; totalPaise: number; currency: string }
export type OnlineOrder = { orderId: string; keyId: string; amountPaise: number; currency: string; businessName: string; provider: string }
export type Template ={ id: string; categorySlug: string; name: string; layout: string; accent: string; background: string; surface: string; ink: string; accentInk: string; serif: boolean }
export type Product = { name: string; price?: string; description?: string; imageUrl?: string; group?: string }
export type SiteContent = {
  shopName: string; tagline?: string; about?: string; phone?: string; whatsApp?: string; email?: string
  address?: string; hours?: string; instagramUrl?: string; facebookUrl?: string; products?: Product[]; acceptOrders?: boolean
}
export type SiteInfo = { source: string; templateId: string | null; content: SiteContent | null; updatedAt: string | null }
export type Managed = {
  id: string; name: string; subdomain: string; status: string; paidUntil: string | null; paidOn?: string | null; siteSource: string
  templateId: string | null; hostingMode: string; categorySlug: string
}
export type BizRequest = {
  id: string; name: string; subdomain: string; categoryId: string; area: string; tagline: string
  hostingMode: 'Hosted' | 'ListingOnly'; externalUrl: string | null; message: string
  status: 'Submitted' | 'Approved' | 'Rejected'; reviewNote: string; createdAt: string; reviewedAt: string | null
  businessId: string | null; requesterEmail: string | null; requesterName: string | null
}
export type NewRequest = {
  name: string; subdomain: string; categoryId: string; area: string; tagline: string
  hostingMode: number; externalUrl: string | null; message: string
}
export type Listing = {
  id: string; name: string; subdomain: string; area: string; tagline: string
  keywords: string[]; paymentOptions: string[]; priceFrom: number | null; priceTo: number | null
}
export type ListingUpdate = Omit<Listing, 'id' | 'name' | 'subdomain'>
export type TeamMember = { userId: string; email: string; displayName: string; isOwner: boolean }
export type Team = { members: TeamMember[]; canManage: boolean; maxLogins: number; notice?: string | null }
export type Staff = { id: string; email: string; displayName: string; role: 'Admin' | 'Manager'; isActive: boolean }
export type StaffList = { members: Staff[]; notice?: string | null }
export type Paged<T> = { items: T[]; total: number; page: number; pageSize: number }
export type Deal = { title: string; text: string; imageUrl: string; buttonText: string; link: string }
export type CallEntry = { id: string; calledBy: string; calledOn: string; phone: string; remark: string }
export type Session = { token: string; email: string; role: 'Owner' | 'Manager' | 'Admin' }

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) { super(message); this.status = status }
}

async function call<T>(method: string, path: string, body?: unknown, token?: string): Promise<T> {
  const res = await fetch(BASE + path, {
    method,
    headers: {
      ...(body instanceof FormData ? {} : { 'content-type': 'application/json' }),
      ...(token ? { authorization: `Bearer ${token}` } : {}),
    },
    body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body),
  })
  if (res.status === 401 && token) {
    // The session ended or the account changed: sign in again.
    sessionStorage.removeItem('onbazr.session')
    window.location.assign('/login')
  }
  if (!res.ok) {
    let msg = res.statusText
    try { const p = await res.json(); msg = p.detail ?? p.title ?? msg } catch { /* no body */ }
    throw new ApiError(res.status, msg)
  }
  return (res.status === 204 ? undefined : await res.json()) as T
}

export const api = {
  categories: () => call<Category[]>('GET', '/api/categories'),
  deals: () => call<{ items: Deal[] }>('GET', '/api/deals'),
  uploadDealMedia: (token: string, file: File) => {
    const fd = new FormData(); fd.append('file', file)
    return call<{ path: string }>('POST', '/api/deals/media', fd, token)
  },
  saveDeals: (token: string, items: Deal[]) => call<{ items: Deal[] }>('PUT', '/api/deals', { items }, token),
  search: (params: Record<string, string>) =>
    call<Paged<Business>>('GET', '/api/businesses?' + new URLSearchParams(
      Object.fromEntries(Object.entries(params).filter(([, v]) => v)))),
  login: (email: string, password: string) =>
    call<{ token: string; email: string; role: Session['role'] }>('POST', '/api/auth/login', { email, password }),
  signUp: (name: string, email: string, password: string) =>
    call<{ token: string; email: string; role: Session['role'] }>('POST', '/api/auth/signup', { name, email, password }),
  requestCode: (email: string) => call<{ sent: boolean }>('POST', '/api/auth/code/request', { email }),
  verifyCode: (email: string, code: string) =>
    call<{ token: string; email: string; role: Session['role'] }>('POST', '/api/auth/code/verify', { email, code }),
  requestSignUpCode: (name: string, email: string) =>
    call<{ sent: boolean }>('POST', '/api/auth/signup-code/request', { name, email }),
  verifySignUpCode: (name: string, email: string, code: string) =>
    call<{ token: string; email: string; role: Session['role'] }>('POST', '/api/auth/signup-code/verify', { name, email, code }),
  setPassword: (token: string, email: string, password: string) =>
    call<{ saved: boolean }>('PUT', '/api/users/password', { email, password }, token),
  templates: (category?: string) => call<Template[]>('GET', '/api/templates' + (category ? `?category=${category}` : '')),
  myBusinesses: (token: string) => call<Managed[]>('GET', '/api/my/businesses', undefined, token),
  getSite: (token: string, id: string) => call<SiteInfo>('GET', `/api/businesses/${id}/site`, undefined, token),
  applyTemplate: (token: string, id: string, templateId: string, content: SiteContent) =>
    call<{ saved: boolean }>('PUT', `/api/businesses/${id}/site/template`, { templateId, content }, token),
  previewTemplate: (token: string, id: string, templateId: string, content: SiteContent) =>
    call<{ html: string }>('POST', `/api/businesses/${id}/site/preview`, { templateId, content }, token),
  uploadImage: (token: string, id: string, photo: Blob) => {
    const fd = new FormData(); fd.append('file', photo, 'photo.jpg')
    return call<{ path: string }>('POST', `/api/businesses/${id}/site/images`, fd, token)
  },
  image: async (token: string, id: string, name: string) => {
    const res = await fetch(`${BASE}/api/businesses/${id}/site/images/${name}`, { headers: { authorization: `Bearer ${token}` } })
    if (!res.ok) throw new Error('Photo not found.')
    return res.blob()
  },
  uploadSite: (token: string, id: string, file: File) => {
    const fd = new FormData(); fd.append('file', file)
    return call<{ files: number }>('POST', `/api/businesses/${id}/site/upload`, fd, token)
  },
  getListing: (token: string, id: string) => call<Listing>('GET', `/api/businesses/${id}/listing`, undefined, token),
  saveListing: (token: string, id: string, body: ListingUpdate) =>
    call<Listing>('PUT', `/api/businesses/${id}/listing`, body, token),
  getTeam: (token: string, id: string) => call<Team>('GET', `/api/businesses/${id}/team`, undefined, token),
  addTeamMember: (token: string, id: string, email: string, name: string, password: string) =>
    call<Team>('POST', `/api/businesses/${id}/team`, { email, name, password: password || null }, token),
  removeTeamMember: (token: string, id: string, userId: string) =>
    call<Team>('DELETE', `/api/businesses/${id}/team/${userId}`, undefined, token),
  staff: (token: string) => call<StaffList>('GET', '/api/staff', undefined, token),
  addStaff: (token: string, email: string, name: string, role: string, password: string) =>
    call<StaffList>('POST', '/api/staff', { email, name, role, password: password || null }, token),
  updateStaff: (token: string, id: string, body: { name: string; role: string; isActive: boolean }) =>
    call<StaffList>('PUT', `/api/staff/${id}`, body, token),
  removeStaff: (token: string, id: string) => call<StaffList>('DELETE', `/api/staff/${id}`, undefined, token),
  requests: (token: string) => call<BizRequest[]>('GET', '/api/business-requests', undefined, token),
  submitRequest: (token: string, body: NewRequest) => call<BizRequest>('POST', '/api/business-requests', body, token),
  approveRequest: (token: string, id: string, note: string) =>
    call<BizRequest>('POST', `/api/business-requests/${id}/approve`, { note }, token),
  rejectRequest: (token: string, id: string, note: string) =>
    call<BizRequest>('POST', `/api/business-requests/${id}/reject`, { note }, token),
  register: (token: string, body: unknown) => call<{ id: string }>('POST', '/api/businesses', body, token),
  shopOrders: (token: string, id: string) => call<ShopOrder[]>('GET', `/api/businesses/${id}/orders`, undefined, token),
  setOrderStatus: (token: string, id: string, orderId: string, status: string) =>
    call<ShopOrder>('POST', `/api/businesses/${id}/orders/${orderId}/status`, { status }, token),
  payments: (token: string, id: string) => call<PaymentSummary[]>('GET', `/api/businesses/${id}/payments`, undefined, token),
  /** The invoice is a ready-made page, so it comes back as text, not JSON. */
  invoiceHtml: async (token: string, id: string, paymentId: string) => {
    const res = await fetch(`${BASE}/api/businesses/${id}/payments/${paymentId}/invoice`, { headers: { authorization: `Bearer ${token}` } })
    if (!res.ok) throw new Error(res.status === 403 ? 'Only the owner can see invoices.' : 'Could not load the invoice.')
    return res.text()
  },
  paymentQuote: (token: string, id: string) =>
    call<PaymentQuote>('GET', `/api/businesses/${id}/payments/quote`, undefined, token),
  startOnlinePayment: (token: string, id: string) =>
    call<OnlineOrder>('POST', `/api/businesses/${id}/payments/online`, undefined, token),
  confirmOnlinePayment: (token: string, id: string, orderId: string) =>
    call<{ paidUntil: string }>('POST', `/api/businesses/${id}/payments/online/confirm`, { orderId }, token),
  calls: (token: string, id: string) => call<CallEntry[]>('GET', `/api/businesses/${id}/calls`, undefined, token),
  addCall: (token: string, id: string, phone: string, remark: string) =>
    call<CallEntry>('POST', `/api/businesses/${id}/calls`, { phone, remark }, token),
  sendNotification: (token: string, id: string, subject: string, message: string) =>
    call<{ sentTo: string; delivered: boolean }>('POST', `/api/businesses/${id}/notification`, { subject, message }, token),
  removeBusiness: (token: string, id: string) => call<void>('DELETE', `/api/businesses/${id}`, undefined, token),
  recordPayment: (token: string, id: string) =>
    call<{ paidUntil: string }>('POST', `/api/businesses/${id}/payments`, undefined, token),
  sendPaymentReminder: (token: string, id: string) =>
    call<{ sentTo: string; ownerName: string; delivered: boolean }>('POST', `/api/businesses/${id}/payment-reminder`, undefined, token),
}
