import { useState } from 'react'
import type { Product } from '../api'
import ConfirmDialog, { type Ask } from '../ConfirmDialog'
import ProductPhoto from './ProductPhoto'

export const MAX_PRODUCTS = 300
export const MAX_GROUPS = 30

/** Starting ideas for each kind of business. Owners can use any name they like. */
const SUGGESTIONS: Record<string, string[]> = {
  fashion: ['Men', 'Women', 'Kids', 'Sarees', 'Kurtas', 'Footwear', 'Accessories'],
  food: ['Starters', 'Biryani', 'Main course', 'Breads', 'Desserts', 'Drinks', 'Snacks'],
  'islamic-gifts': ['Prayer items', 'Books', 'Gifts', 'Dates and Zamzam', 'Tasbeeh', 'Home decor'],
  perfume: ['Attar', 'Perfume sprays', 'Oud', 'Gift sets', 'Burners and bakhoor'],
  services: ['Services', 'Packages', 'Repairs', 'Consultation'],
}
const generic = ['Popular', 'New arrivals', 'Offers']

type Props = {
  token: string; businessId: string; categorySlug: string
  products: Product[]; onChange: (products: Product[]) => void
}

const key = (s?: string) => (s ?? '').trim().toLowerCase()

/** Products grouped under the owner's own categories. The list is flat underneath; "group" is just a label on each product. */
export default function ProductsEditor({ token, businessId, categorySlug, products, onChange }: Props) {
  // Categories the owner created that have no product yet, so an empty category does not vanish.
  const [empty, setEmpty] = useState<string[]>([])
  const [newGroup, setNewGroup] = useState('')
  const [ask, setAsk] = useState<Ask | null>(null)   // the question window, when one is open
  const [error, setError] = useState('')

  const used: string[] = []
  for (const p of products) {
    const g = (p.group ?? '').trim()
    if (g && !used.some(u => key(u) === key(g))) used.push(g)
  }
  const groups = [...used, ...empty.filter(e => !used.some(u => key(u) === key(e)))]
  const suggestions = [...(SUGGESTIONS[categorySlug] ?? []), ...generic].filter(s => !groups.some(g => key(g) === key(s)))
  const atLimit = products.length >= MAX_PRODUCTS

  function addGroup(name: string) {
    const g = name.trim()
    setError('')
    if (!g) return
    if (groups.some(x => key(x) === key(g))) { setError('You already have a category with that name.'); return }
    if (groups.length >= MAX_GROUPS) { setError(`You can have up to ${MAX_GROUPS} categories.`); return }
    setEmpty([...empty, g]); setNewGroup('')
  }

  function addProduct(group: string) {
    setError('')
    if (atLimit) { setError(`You can list up to ${MAX_PRODUCTS} products.`); return }
    onChange([...products, { name: '', group }])
  }

  const update = (i: number, patch: Partial<Product>) => onChange(products.map((p, j) => (j === i ? { ...p, ...patch } : p)))
  const remove = (i: number) => onChange(products.filter((_, j) => j !== i))

  function rename(from: string, to: string) {
    const name = to.trim()
    if (!name || key(name) === key(from)) return
    if (groups.some(g => key(g) === key(name))) { setError('You already have a category with that name.'); return }
    setError('')
    onChange(products.map(p => (key(p.group) === key(from) ? { ...p, group: name } : p)))
    setEmpty(empty.map(e => (key(e) === key(from) ? name : e)))
  }

  function doRemoveGroup(g: string) {
    onChange(products.map(p => (key(p.group) === key(g) ? { ...p, group: '' } : p)))
    setEmpty(empty.filter(e => key(e) !== key(g)))
  }

  function removeGroup(g: string) {
    const n = products.filter(p => key(p.group) === key(g)).length
    if (n === 0) { doRemoveGroup(g); return }   // an empty category needs no question
    setAsk({
      title: `Remove the category "${g}"?`,
      message: `Its ${n} product${n === 1 ? '' : 's'} will stay on your site, without a category.`,
      confirmLabel: 'Remove category', danger: true,
      onConfirm: () => doRemoveGroup(g),
    })
  }

  function card(p: Product, i: number) {
    return (
      <div key={i} className="cols prod">
        <label>Name<input required maxLength={120} value={p.name} onChange={e => update(i, { name: e.target.value })} /></label>
        <label>Price<input maxLength={40} value={p.price ?? ''} onChange={e => update(i, { price: e.target.value })} placeholder="Rs 500" /></label>
        <label>Description<input maxLength={300} value={p.description ?? ''} onChange={e => update(i, { description: e.target.value })} /></label>
        <label>Category
          <select value={p.group ?? ''} onChange={e => update(i, { group: e.target.value })}>
            <option value="">No category</option>
            {groups.map(g => <option key={g} value={g}>{g}</option>)}
          </select>
        </label>
        <ProductPhoto token={token} businessId={businessId} value={p.imageUrl ?? ''} onChange={url => update(i, { imageUrl: url })} />
        <button type="button" className="link" onClick={() => remove(i)}>Remove product</button>
      </div>
    )
  }

  const loose = products.map((p, i) => ({ p, i })).filter(x => !(x.p.group ?? '').trim())

  return (
    <div className="products-editor">
      {ask && <ConfirmDialog ask={ask} onCancel={() => setAsk(null)} />}
      <p className="muted">
        {products.length} product{products.length === 1 ? '' : 's'} (up to {MAX_PRODUCTS}). Group them in your own categories,
        for example {(SUGGESTIONS[categorySlug] ?? generic).slice(0, 3).join(', ')}. Visitors see one heading per category.
      </p>

      <div className="cat-add">
        <label>New category
          <input maxLength={40} value={newGroup} placeholder="Type a category name"
            onChange={e => setNewGroup(e.target.value)}
            onKeyDown={e => { if (e.key === 'Enter') { e.preventDefault(); addGroup(newGroup) } }} />
        </label>
        <button type="button" className="btn secondary" onClick={() => addGroup(newGroup)}>Add category</button>
      </div>
      {suggestions.length > 0 && (
        <p className="chips">
          <span className="muted">Quick add: </span>
          {suggestions.map(s => <button type="button" key={s} className="chip-btn" onClick={() => addGroup(s)}>+ {s}</button>)}
        </p>
      )}
      {error && <p className="error" role="alert">{error}</p>}

      {groups.map(g => (
        <section key={g} className="prod-group" aria-label={`Category ${g}`}>
          <div className="group-head">
            <input className="group-title" aria-label="Category name" maxLength={40} defaultValue={g}
              onBlur={e => { rename(g, e.target.value); e.target.value = g }} />
            <span className="muted">{products.filter(p => key(p.group) === key(g)).length} products</span>
            <button type="button" className="link" onClick={() => removeGroup(g)}>Remove category</button>
          </div>
          {products.map((p, i) => (key(p.group) === key(g) ? card(p, i) : null))}
          <button type="button" className="btn secondary" disabled={atLimit} onClick={() => addProduct(g)}>+ Add a product to {g}</button>
        </section>
      ))}

      <section className="prod-group" aria-label="Products without a category">
        <div className="group-head"><strong>{groups.length ? 'Products without a category' : 'Products'}</strong>
          <span className="muted">{loose.length} products</span></div>
        {loose.map(x => card(x.p, x.i))}
        <button type="button" className="btn secondary" disabled={atLimit} onClick={() => addProduct('')}>+ Add a product</button>
      </section>
    </div>
  )
}
