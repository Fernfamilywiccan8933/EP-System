import { useEffect, useRef, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

type AdminRowActionProps = {
  id: string
  title: string
  confirmLabel: string
  busy: boolean
  error?: string
  destructive?: boolean
  disabled?: boolean
  onCancel: () => void
  onConfirm: () => void | Promise<void>
  children: ReactNode
}

export function AdminRowAction({ id, title, confirmLabel, busy, error, destructive, disabled,
  onCancel, onConfirm, children }: AdminRowActionProps) {
  const { t } = useTranslation()
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => { heading.current?.focus() }, [])

  return (
    <form id={id} aria-labelledby={`${id}-title`} className="admin-row-panel"
      onKeyDown={(event) => {
        if (event.key === 'Escape' && !busy) {
          event.preventDefault()
          event.stopPropagation()
          onCancel()
        }
      }}
      onSubmit={(event) => {
        event.preventDefault()
        if (!busy && !disabled) void onConfirm()
      }}>
      <h2 ref={heading} id={`${id}-title`} tabIndex={-1}>{title}</h2>
      {children}
      {error ? <p className="form-card__error" role="alert">{error}</p> : null}
      <div className="admin-row-actions">
        <button type="submit" className={`btn ${destructive ? 'btn--destructive' : 'btn--primary'}`}
          disabled={disabled} aria-disabled={busy || undefined}>{confirmLabel}</button>
        <button type="button" className="btn btn--secondary" disabled={busy} onClick={onCancel}>
          {t('adminActions.cancel')}
        </button>
        <span role="status" className="admin-progress">{busy ? t('adminActions.working') : null}</span>
      </div>
    </form>
  )
}

export function AdminActionSuccess({ message }: { message: string | null }) {
  const { t } = useTranslation()
  return <p className={message ? 'admin-action-success' : 'admin-action-success--empty'} role="status">{message ? t(message) : null}</p>
}
