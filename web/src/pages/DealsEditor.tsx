import { useEffect, useState } from 'react'
import { api, type Deal } from '../api'

export const isVideo = (url: string) => /\.(mp4|webm)$/i.test(url)

// Big camera photos are shrunk in the browser first (max 1600 px wide, WebP). GIFs and videos go up unchanged.
async function shrink(file: File): Promise<File> {
  if (!/^image\/(jpeg|png|webp)$/.test(file.type)) return file
  try {
    const bmp = await createImageBitmap(file)
    const scale = Math.min(1, 1600 / Math.max(bmp.width, bmp.height))
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bmp.width * scale); canvas.height = Math.round(bmp.height * scale)
    canvas.getContext('2d')!.drawImage(bmp, 0, 0, canvas.width, canvas.height)
    const blob = await new Promise<Blob | null>(res => canvas.toBlob(res, 'image/webp', 0.85))
    return blob && blob.size < file.size ? new File([blob], 'deal.webp', { type: 'image/webp' }) : file
  } catch { return file }
}

const blank: Deal = { title: '', text: '', imageUrl: '', buttonText: '', link: '' }

// Admin only: the cards in the "Deals / Offers" section at the top of the home page.
// Add, edit, reorder or remove cards, then save once. No cards means the section is hidden.
export default function DealsEditor({ token }: { token: string }) {
  const [items, setItems] = useState<Deal[]>([])
  const [state, setState] = useState<{ ok: boolean; msg: string } | null>(null)
  useEffect(() => { api.deals().then(d => setItems(d.items)).catch(() => {}) }, [])

  const change = (i: number, patch: Partial<Deal>) => { setItems(l => l.map((d, j) => j === i ? { ...d, ...patch } : d)); setState(null) }
  async function upload(i: number, input: HTMLInputElement) {
    const picked = input.files?.[0]
    if (!picked) return
    setState({ ok: true, msg: 'Uploading...' })
    try {
      const file = await shrink(picked)
      const r = await api.uploadDealMedia(token, file); change(i, { imageUrl: r.path }); setState({ ok: true, msg: 'Uploaded. Press Save to publish it.' }) }
    catch (err) { setState({ ok: false, msg: (err as Error).message }) }
    input.value = ''
  }
  const remove = (i: number) => {
    setItems(l => l.filter((_, j) => j !== i)); setState(null)
    setEditing(e => e === null || e === i ? null : e > i ? e - 1 : e)
  }
  const move = (i: number, by: number) => {
    const j = i + by
    if (j < 0 || j >= items.length) return
    setItems(l => { const n = [...l];[n[i], n[j]] = [n[j], n[i]]; return n })
    setEditing(e => e === i ? j : e === j ? i : e)
  }

  // Which deal is open for editing. Every other deal shows as a short summary with an Edit button.
  const [editing, setEditing] = useState<number | null>(null)

  /** Closes the open form, but only when it has a title, because a deal without one cannot be saved. */
  function closeOpen(): boolean {
    if (editing !== null && !items[editing]?.title.trim()) { setState({ ok: false, msg: 'Give this deal a title first.' }); return false }
    return true
  }
  const edit = (i: number) => { if (closeOpen()) { setEditing(i); setState(null) } }
  const done = () => { if (closeOpen()) { setEditing(null); setState({ ok: true, msg: 'Press Save to publish your changes.' }) } }
  const add = () => { if (closeOpen()) { setItems(l => [...l, { ...blank }]); setEditing(items.length); setState(null) } }

  async function save(e: React.FormEvent) {
    e.preventDefault()
    if (!closeOpen()) return
    try { const r = await api.saveDeals(token, items); setItems(r.items); setEditing(null); setState({ ok: true, msg: 'Saved.' }) }
    catch (err) { setState({ ok: false, msg: (err as Error).message }) }
  }

  return (
    <form onSubmit={save} className="deals-edit">
      <h3>Deals / Offers</h3>
      {items.length === 0 && <p className="muted">No deals yet. The section is hidden on the home page.</p>}
      {items.map((d, i) => editing !== i ? (
        <div key={i} className="deal-sum">
          <div className="deal-thumb">
            {d.imageUrl ? (isVideo(d.imageUrl) ? <video src={d.imageUrl} muted playsInline /> : <img src={d.imageUrl} alt="" />) : <span>No picture</span>}
          </div>
          <div className="deal-info">
            <strong>{d.title || 'Untitled deal'}</strong>
            {d.text && <div className="muted">{d.text}</div>}
            {d.buttonText && <div className="muted">Button: {d.buttonText}{d.link ? ' \u2192 ' + d.link : ''}</div>}
          </div>
          <div className="deal-actions">
            <button type="button" className="btn" onClick={() => edit(i)}>Edit</button>
            <button type="button" className="btn secondary" onClick={() => move(i, -1)} disabled={i === 0} aria-label="Move up">&uarr;</button>
            <button type="button" className="btn secondary" onClick={() => move(i, 1)} disabled={i === items.length - 1} aria-label="Move down">&darr;</button>
            <button type="button" className="btn secondary" onClick={() => remove(i)}>Remove</button>
          </div>
        </div>
      ) : (
        <fieldset key={i}>
          <legend>Deal {i + 1}</legend>
          <div className="cols">
            <label>Title<input required maxLength={80} value={d.title} onChange={e => change(i, { title: e.target.value })} /></label>
            <label>Text<input maxLength={200} value={d.text} onChange={e => change(i, { text: e.target.value })} /></label>
            <div className="media-pick">
              <label>Picture or short video
                <input type="file" accept="image/jpeg,image/png,image/webp,image/gif,video/mp4,video/webm" onChange={e => upload(i, e.target)} />
              </label>
              {d.imageUrl && (
                <div className="media-prev">
                  {isVideo(d.imageUrl) ? <video src={d.imageUrl} muted playsInline controls /> : <img src={d.imageUrl} alt="" />}
                  <button type="button" className="btn secondary" onClick={() => change(i, { imageUrl: '' })}>Remove file</button>
                </div>
              )}
            </div>
            <label>Button text<input maxLength={30} value={d.buttonText} onChange={e => change(i, { buttonText: e.target.value })} /></label>
            <label>Button link<input maxLength={500} placeholder="https://..." value={d.link} onChange={e => change(i, { link: e.target.value })} /></label>
          </div>
          <div className="row-actions">
            <button type="button" className="btn" onClick={done}>Done</button>
            <button type="button" className="btn secondary" onClick={() => remove(i)}>Remove</button>
          </div>
        </fieldset>
      ))}
      <p>
        <button type="button" className="btn secondary" disabled={items.length >= 12} onClick={add}>Add a deal</button>
        <button type="submit" className="btn">Save</button>
        {state && <span className={state.ok ? 'ok' : 'error'} role="status">{state.msg}</span>}
      </p>
    </form>
  )
}
