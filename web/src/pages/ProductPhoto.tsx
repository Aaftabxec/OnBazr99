import { useEffect, useState } from 'react'
import { api } from '../api'

/** Shrinks a photo to 1600px JPEG before upload. This also drops camera data such as location. */
async function shrink(file: File): Promise<Blob> {
  const image = await createImageBitmap(file)
  const scale = Math.min(1, 1600 / Math.max(image.width, image.height))
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(image.width * scale)
  canvas.height = Math.round(image.height * scale)
  const g = canvas.getContext('2d')!
  g.fillStyle = '#fff' // transparent areas would otherwise turn black
  g.fillRect(0, 0, canvas.width, canvas.height)
  g.drawImage(image, 0, 0, canvas.width, canvas.height)
  return new Promise((ok, fail) =>
    canvas.toBlob(b => (b ? ok(b) : fail(new Error('Could not read that photo.'))), 'image/jpeg', 0.85))
}

type Props = { token: string; businessId: string; value: string; onChange: (url: string) => void }

export default function ProductPhoto({ token, businessId, value, onChange }: Props) {
  const [preview, setPreview] = useState('')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const uploaded = value.startsWith('images/')

  useEffect(() => {
    if (!uploaded) return
    let url = ''
    let stale = false
    api.image(token, businessId, value.slice('images/'.length))
      .then(blob => { if (!stale) setPreview(url = URL.createObjectURL(blob)) })
      .catch(() => setPreview(''))
    return () => { stale = true; if (url) URL.revokeObjectURL(url) }
  }, [token, businessId, value, uploaded])

  async function pick(input: HTMLInputElement) {
    const file = input.files?.[0]
    input.value = ''
    if (!file) return
    setError(''); setBusy(true)
    try {
      const photo = await shrink(file).catch(() => { throw new Error('Choose a JPG, PNG or WebP photo.') })
      onChange((await api.uploadImage(token, businessId, photo)).path)
    } catch (err) { setError((err as Error).message) } finally { setBusy(false) }
  }

  return (
    <div className="photo">
      {uploaded ? (
        <>
          {preview && <img className="thumb" src={preview} alt="Product photo" />}
          <button type="button" className="link" onClick={() => onChange('')}>Remove photo</button>
        </>
      ) : (
        <>
          <label>Photo<input type="file" accept="image/jpeg,image/png,image/webp" disabled={busy}
            onChange={e => pick(e.target)} /></label>
          <label>or image link<input type="url" value={value} onChange={e => onChange(e.target.value)} /></label>
        </>
      )}
      {busy && <span className="muted">Uploading...</span>}
      {error && <span className="error" role="alert">{error}</span>}
    </div>
  )
}
