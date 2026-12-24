import { useEffect, useState, type KeyboardEvent } from 'react'
import { api, type Business, type Category } from '../api'
import { Icon } from './Art'

// Everyday words people type, so "attar" or "biryani" finds the right category.
const RELATED: Record<string, string[]> = {
  fashion: ['clothes', 'clothing', 'dress', 'tailor', 'boutique', 'saree', 'kurta', 'abaya', 'burqa', 'shoes', 'footwear'],
  food: ['biryani', 'restaurant', 'hotel', 'cafe', 'tiffin', 'bakery', 'cake', 'sweets', 'kebab', 'snacks', 'catering'],
  'islamic-gifts': ['gift', 'quran', 'tasbih', 'prayer mat', 'janamaz', 'dates', 'hijab', 'frames'],
  perfume: ['attar', 'ittar', 'scent', 'fragrance', 'oud', 'deodorant', 'bakhoor', 'incense'],
  services: ['repair', 'salon', 'plumber', 'electrician', 'mechanic', 'laundry', 'printing', 'tuition', 'mobile repair'],
}

/** The related word that matched, '' when the category name itself matched, or null for no match. */
function matchCategory(c: Category, typed: string): string | null {
  const starts = (text: string) => text.toLowerCase().split(' ').some(w => w.startsWith(typed))
  if (starts(c.name) || c.name.toLowerCase().startsWith(typed)) return ''
  return RELATED[c.slug]?.find(w => starts(w) || w.startsWith(typed)) ?? null
}

type Item = { key: string; icon: string; label: string; note: string; pick: () => void }

type Props = {
  value: string; categories: Category[]
  onType: (text: string) => void; onSearch: (text: string) => void; onCategory: (slug: string) => void
}

export default function SearchBox({ value, categories, onType, onSearch, onCategory }: Props) {
  const [text, setText] = useState(value)
  const [seen, setSeen] = useState(value)
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const [found, setFound] = useState<{ q: string; items: Business[] }>({ q: '', items: [] })
  // Follow the address bar, for example after Back or a category click.
  if (value !== seen) { setSeen(value); setText(value) }
  const typed = text.trim().toLowerCase()

  useEffect(() => {
    if (!open || !typed) return
    let stale = false
    const t = setTimeout(() => {
      api.search({ q: typed, pageSize: '5' })
        .then(r => { if (!stale) setFound({ q: typed, items: r.items }) }).catch(() => {})
    }, 200)
    return () => { stale = true; clearTimeout(t) }
  }, [typed, open])

  const close = () => { setOpen(false); setActive(-1) }
  const items: Item[] = []
  if (typed) {
    for (const c of categories) {
      const word = matchCategory(c, typed)
      if (word !== null) items.push({ key: 'c-' + c.slug, icon: c.slug, label: c.name,
        note: word ? `Category for "${word}"` : 'Category', pick: () => { setText(''); onCategory(c.slug) } })
    }
    if (found.q === typed) for (const b of found.items) items.push({ key: 'b-' + b.id, icon: b.categorySlug, label: b.name,
      note: b.area, pick: () => { setText(b.name); onSearch(b.name) } })
    items.push({ key: 'search', icon: 'search', label: `Search for "${text.trim()}"`, note: '', pick: () => onSearch(text.trim()) })
  }
  const shown = open && items.length > 0

  function choose(item: Item) { close(); item.pick() }
  function keys(e: KeyboardEvent) {
    if (e.key === 'Escape') { close(); return }
    if (e.key === 'Enter') {
      if (shown && items[active]) choose(items[active])
      else if (typed) { close(); onSearch(text.trim()) }
      return
    }
    if ((e.key === 'ArrowDown' || e.key === 'ArrowUp') && items.length) {
      e.preventDefault(); setOpen(true)
      const step = e.key === 'ArrowDown' ? 1 : -1
      setActive(a => a < 0 && step < 0 ? items.length - 1 : (a + step + items.length) % items.length)
    }
  }

  return (
    <div className="search top-search">
      <input placeholder="Search perfumes, attar, tailors, biryani..." value={text} aria-label="Search businesses"
        role="combobox" aria-expanded={shown} aria-controls="suggestions" aria-autocomplete="list" autoComplete="off"
        aria-activedescendant={shown && active >= 0 && items[active] ? `sg-${items[active].key}` : undefined}
        onChange={e => { setText(e.target.value); setOpen(true); setActive(-1); onType(e.target.value) }}
        onFocus={() => setOpen(true)} onBlur={close} onKeyDown={keys} />
      <Icon name="search" />
      {shown && (
        <ul id="suggestions" className="suggest" role="listbox">
          {items.map((it, i) => (
            <li key={it.key} id={`sg-${it.key}`} role="option" aria-selected={i === active} className={i === active ? 'on' : ''}
              // mousedown, not click: the input's blur would close the list first.
              onMouseDown={e => { e.preventDefault(); choose(it) }} onMouseEnter={() => setActive(i)}>
              <Icon name={it.icon} size={20} />
              <span>{it.label}</span>
              <small>{it.note}</small>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
