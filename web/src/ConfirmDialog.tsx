import { useEffect, useRef } from 'react'

export type Ask = {
  title: string
  message: string
  confirmLabel: string
  /** Red confirm button, for things that are hard to undo. */
  danger?: boolean
  /** A message with a single OK button, for telling the person something rather than asking. */
  infoOnly?: boolean
  onConfirm: () => void
}

/** A small question window shown inside the page, instead of the browser's own box. Escape or a click outside cancels. */
export default function ConfirmDialog({ ask, onCancel }: { ask: Ask; onCancel: () => void }) {
  const confirmRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    confirmRef.current?.focus()
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onCancel() }
    document.addEventListener('keydown', onKey)
    const scroll = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => { document.removeEventListener('keydown', onKey); document.body.style.overflow = scroll }
  }, [onCancel])

  return (
    <div className="modal-back" onMouseDown={e => { if (e.target === e.currentTarget) onCancel() }}>
      <div className="modal modal-small" role="alertdialog" aria-modal="true" aria-labelledby="ask-title" aria-describedby="ask-msg">
        <h3 id="ask-title">{ask.title}</h3>
        <p id="ask-msg" className="ask-msg">{ask.message}</p>
        <div className="modal-actions">
          {!ask.infoOnly && <button type="button" className="btn secondary" onClick={onCancel}>Cancel</button>}
          <button type="button" className={ask.danger ? 'btn danger-solid' : 'btn'} ref={confirmRef}
            onClick={() => { ask.onConfirm(); onCancel() }}>{ask.confirmLabel}</button>
        </div>
      </div>
    </div>
  )
}
