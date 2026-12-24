import { useState } from 'react'
import { api, type SiteContent, type Template } from '../api'

function Mini({ t, name }: { t: Template; name: string }) {
  const banner = t.layout.toLowerCase() === 'banner'
  return (
    <div className={`mini ${t.layout.toLowerCase()}`} aria-hidden="true"
      style={{ background: t.background, color: t.ink, fontFamily: t.serif ? 'Georgia, serif' : undefined }}>
      <div className="mini-bar" style={{ background: t.surface }}><span>{name}</span><span>&#9776;</span></div>
      <div className="mini-hero" style={banner ? { background: t.accent, color: t.accentInk } : undefined}>
        <b>{name}</b>
        <i style={{ background: banner ? t.accentInk : t.accent }} />
        {t.layout.toLowerCase() === 'split' && <em style={{ background: t.accent }} />}
      </div>
      <div className="mini-items">
        {[0, 1, 2].map(i => <span key={i} style={{ background: t.layout.toLowerCase() === 'minimal' ? `${t.accent}33` : t.surface, border: `1px solid ${t.accent}44` }} />)}
      </div>
    </div>
  )
}

type Props = {
  token: string; businessId: string; templates: Template[]; selected: string
  content: SiteContent; onSelect: (id: string) => void
}

export default function TemplatePicker({ token, businessId, templates, selected, content, onSelect }: Props) {
  const [html, setHtml] = useState('')
  const [phone, setPhone] = useState(false)
  const [error, setError] = useState('')
  const name = content.shopName.trim() || 'Your shop'

  async function preview(templateId: string) {
    setError('')
    try { setHtml((await api.previewTemplate(token, businessId, templateId, content)).html) }
    catch (err) { setHtml(''); setError((err as Error).message) }
  }

  return (
    <>
      <ul className="tpls">
        {templates.map(t => (
          <li key={t.id}>
            <button type="button" className={'tpl' + (selected === t.id ? ' on' : '')} aria-pressed={selected === t.id}
              onClick={() => { onSelect(t.id); if (html) preview(t.id) }}>
              <Mini t={t} name={name} />
              <span className="tpl-name">{t.name}{selected === t.id && <span aria-hidden="true">&#10003;</span>}</span>
            </button>
          </li>
        ))}
      </ul>
      <p>
        <button type="button" className="btn secondary" disabled={!selected} onClick={() => preview(selected)}>
          {html ? 'Refresh preview' : 'Preview with my details'}
        </button>
        {html && <>
          <button type="button" className="btn secondary" onClick={() => setPhone(!phone)}>{phone ? 'Computer size' : 'Phone size'}</button>
          <button type="button" className="link" onClick={() => setHtml('')}>Close preview</button>
        </>}
      </p>
      {error && <p className="error" role="alert">{error}</p>}
      {html && <iframe className={'preview' + (phone ? ' phone' : '')} title="Website preview" sandbox="" srcDoc={html} />}
    </>
  )
}
