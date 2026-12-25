import { useEffect, useMemo, useState, type FormEvent } from 'react'
import { Link, Navigate, useParams } from 'react-router-dom'
import { api, type Managed, type Product, type SiteContent, type Template } from '../api'
import { useAuth } from '../auth'
import ListingForm from './ListingForm'
import TeamForm from './TeamForm'
import OrdersPanel from './OrdersPanel'
import PaymentsPanel from './PaymentsPanel'
import PayButton from './PayButton'
import PlanStatus from './PlanStatus'
import ProductsEditor from './ProductsEditor'
import TemplatePicker from './TemplatePicker'

const blank: SiteContent = { shopName: '', products: [] }

export default function ManageSite() {
  const { id = '' } = useParams()
  const { session } = useAuth()
  const [biz, setBiz] = useState<Managed | null>(null)
  const [templates, setTemplates] = useState<Template[]>([])
  const [showAll, setShowAll] = useState(false)
  const [templateId, setTemplateId] = useState('')
  const [content, setContent] = useState<SiteContent>(blank)
  const [tab, setTab] = useState<'listing' | 'team' | 'template' | 'products' | 'orders' | 'payments' | 'upload'>('listing')
  const [newOrders, setNewOrders] = useState(0)
  const [file, setFile] = useState<File | null>(null)
  const [msg, setMsg] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const token = session?.token ?? ''

  useEffect(() => {
    if (!token) return
    api.templates().then(setTemplates).catch(() => {})
    api.myBusinesses(token).then(list => {
      const b = list.find(x => x.id === id) ?? null
      setBiz(b)
      return api.getSite(token, id).then(s => {
        setTemplateId(s.templateId ?? '')
        setContent(s.content ?? { ...blank, shopName: b?.name ?? '' })
        // A hosted shop with no website yet starts on the template builder, not on the listing form.
        if (b && b.hostingMode === 'Hosted' && !s.templateId && b.siteSource !== 'Upload') setTab('template')
      })
    }).catch(e => setError(e.message))
  }, [token, id])

  const visible = useMemo(
    () => templates.filter(t => showAll || !biz || t.categorySlug === biz.categorySlug), [templates, showAll, biz])

  const hosted = !biz || biz.hostingMode === 'Hosted'
  if (!session) return <Navigate to="/login" replace />
  const set = (k: keyof SiteContent) => (e: { target: { value: string } }) => setContent({ ...content, [k]: e.target.value })
  const products = content.products ?? []
  const setProducts = (list: Product[]) => setContent({ ...content, products: list })
  // Products live on the template site, so an uploaded site (a zip) has no product list to edit here.
  const templateSite = hosted && biz?.siteSource !== 'Upload'

  const ordersSwitch = (
    <label className="inline orders-switch">
      <input type="checkbox" checked={content.acceptOrders !== false}
        onChange={e => setContent({ ...content, acceptOrders: e.target.checked })} />
      {' '}Let visitors add products to a cart and place orders on my website (they pay you directly)
    </label>
  )

  async function publish(chosen: string) {
    setError(''); setMsg(''); setBusy(true)
    try {
      // Products named but left blank cannot be saved; drop them rather than refuse everything.
      const clean = { ...content, products: products.filter(p => p.name.trim()).map(p => ({ ...p, price: p.price?.replace(/\bRs\.?\s*(?=\d)/gi, '₹') })) }
      await api.applyTemplate(token, id, chosen, clean)
      setContent(clean); setTemplateId(chosen)
      setMsg(biz && biz.status !== 'Active' ? 'Saved. Pay the yearly fee below to make your site public.' : 'Saved and published.')
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  async function save(e: FormEvent) {
    e.preventDefault()
    if (!templateId) { setError('Pick a template first.'); return }
    await publish(templateId)
  }

  // The Products tab saves with the design already chosen, or the first design for this kind of shop.
  async function saveProducts() {
    const chosen = templateId || visible[0]?.id || templates[0]?.id
    if (!chosen) { setError('Templates could not be loaded. Reload the page and try again.'); return }
    await publish(chosen)
  }

  async function upload(e: FormEvent) {
    e.preventDefault(); setError(''); setMsg('')
    if (!file) { setError('Choose a zip file first.'); return }
    setBusy(true)
    try { const r = await api.uploadSite(token, id, file); setMsg(`Uploaded ${r.files} files. Open "View site" to see it.`) }
    catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  // Long forms put this next to their button; a message at the top of the page would be off screen.
  const feedback = <>
    {error && <p className="error" role="alert">{error}</p>}
    {msg && <p className="ok" role="status">{msg}
      {templateSite && biz && <> <a href={`/sites/${biz.subdomain}/`} target="_blank" rel="noopener noreferrer">View your site &rarr;</a></>}</p>}
  </>

  return (
    <div className="panel">
      <p><Link to="/admin">&larr; Back</Link></p>
      <h2>Manage website{biz ? `: ${biz.name}` : ''}</h2>
      {biz && hosted && <p><a className="btn secondary" href={`/sites/${biz.subdomain}/`} target="_blank" rel="noopener noreferrer">View site</a>
        {biz.status !== 'Active' && <span className="muted"> The site goes public once the annual payment is recorded.</span>}</p>}

      {biz?.paidUntil && <PlanStatus paidUntil={biz.paidUntil} />}

      <div className="tabs" role="tablist">
        <button role="tab" aria-selected={tab === 'listing'} className={tab === 'listing' ? 'on' : ''} onClick={() => setTab('listing')}>Listing and keywords</button>
        <button role="tab" aria-selected={tab === 'team'} className={tab === 'team' ? 'on' : ''} onClick={() => setTab('team')}>Team logins</button>
        <button role="tab" aria-selected={tab === 'payments'} className={tab === 'payments' ? 'on' : ''} onClick={() => setTab('payments')}>Payments and invoices</button>
        {hosted && <>
        {templateSite && <button role="tab" aria-selected={tab === 'products'} className={tab === 'products' ? 'on' : ''} onClick={() => setTab('products')}>Products</button>}
        <button role="tab" aria-selected={tab === 'orders'} className={tab === 'orders' ? 'on' : ''} onClick={() => setTab('orders')}>
          Orders{newOrders > 0 ? ` (${newOrders} new)` : ''}</button>
        <button role="tab" aria-selected={tab === 'template'} className={tab === 'template' ? 'on' : ''} onClick={() => setTab('template')}>Build your website (templates)</button>
        <button role="tab" aria-selected={tab === 'upload'} className={tab === 'upload' ? 'on' : ''} onClick={() => setTab('upload')}>Upload your own site</button>
        </>}
      </div>

      {tab !== 'template' && tab !== 'products' && <>
        {error && <p className="error" role="alert">{error}</p>}
        {msg && <p className="ok" role="status">{msg}</p>}
      </>}

      {tab === 'listing' ? (
        <ListingForm token={token} id={id} />
      ) : tab === 'team' ? (
        <TeamForm token={token} id={id} />
      ) : tab === 'template' ? (
        <form onSubmit={save}>
          <p className="muted">
            Make your own website on OnBazr in three steps: pick a design, add your shop details and products, then press
            <strong> Save and publish</strong>. You can come back and change it any time.
            {biz && biz.status !== 'Active' && ' Your site becomes public once the annual payment is recorded.'}
          </p>
          <h3>1. Choose a template</h3>
          <label className="inline"><input type="checkbox" checked={showAll} onChange={e => setShowAll(e.target.checked)} /> Show templates from all categories</label>
          <TemplatePicker token={token} businessId={id} templates={visible} selected={templateId} content={content} onSelect={setTemplateId} />

          <h3>2. Fill in your details</h3>
          <div className="cols">
            <label>Shop name<input required value={content.shopName} onChange={set('shopName')} /></label>
            <label>Tagline<input value={content.tagline ?? ''} onChange={set('tagline')} /></label>
            <label>Phone<input value={content.phone ?? ''} onChange={set('phone')} /></label>
            <label>WhatsApp number<input value={content.whatsApp ?? ''} onChange={set('whatsApp')} placeholder="91XXXXXXXXXX" /></label>
            <label>Email<input type="email" value={content.email ?? ''} onChange={set('email')} /></label>
            <label>Address<input value={content.address ?? ''} onChange={set('address')} /></label>
            <label>Opening hours<input value={content.hours ?? ''} onChange={set('hours')} /></label>
            <label>Instagram link<input type="url" value={content.instagramUrl ?? ''} onChange={set('instagramUrl')} /></label>
            <label>Facebook link<input type="url" value={content.facebookUrl ?? ''} onChange={set('facebookUrl')} /></label>
          </div>
          <label>About your shop<textarea rows={4} value={content.about ?? ''} onChange={set('about')} /></label>

          <h3>3. Products</h3>
          {ordersSwitch}
          <ProductsEditor token={token} businessId={id} categorySlug={biz?.categorySlug ?? ''} products={products} onChange={setProducts} />
          <button className="btn" disabled={busy}>{busy ? 'Publishing…' : 'Save and publish'}</button>
          {feedback}
          {biz && <PayButton token={token} businessId={id} name={biz.name} renew={biz.status === 'Active'} heading="4. Payment"
            onError={setError}
            onPaid={async () => {
              setMsg('Payment received. Your website is live.')
              setBiz((await api.myBusinesses(token)).find(x => x.id === id) ?? null)
            }} />}
        </form>
      ) : tab === 'products' ? (
        <div>
          <h3>Your products</h3>
          {ordersSwitch}
          <ProductsEditor token={token} businessId={id} categorySlug={biz?.categorySlug ?? ''} products={products} onChange={setProducts} />
          <p>
            <button type="button" className="btn" disabled={busy} onClick={saveProducts}>{busy ? 'Saving…' : 'Save products'}</button>
            {!templateId && <span className="muted"> A design is chosen for you. Change it any time under &ldquo;Build your website&rdquo;.</span>}
          </p>
          {feedback}
        </div>
      ) : tab === 'payments' ? (
        <PaymentsPanel token={token} businessId={id} />
      ) : tab === 'orders' ? (
        <OrdersPanel token={token} businessId={id} onCount={setNewOrders} />
      ) : (
        <form onSubmit={upload}>
          <p>Upload a <strong>.zip</strong> of your static website (HTML, CSS, JavaScript, images, fonts). It must have an <code>index.html</code> at the top level.
            Server-side code such as PHP or .NET files is not accepted. Uploading replaces your current site.</p>
          <label>Zip file<input type="file" accept=".zip,application/zip" onChange={e => setFile(e.target.files?.[0] ?? null)} /></label>
          <button className="btn" disabled={busy}>Upload site</button>
        </form>
      )}
    </div>
  )
}
