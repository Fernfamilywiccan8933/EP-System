import { useId } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../api/httpClient'
import type { TenderStatus } from '../../api/tenderApi'
import { direction, languageFor, localDateInput } from './tenderPresentation'

export function TenderError({ error, retry, action = 'loadFailed' }: {
  error: unknown
  retry?: () => void
  action?: 'loadFailed' | 'saveFailed' | 'publishFailed'
}) {
  const { t } = useTranslation()
  const status = error instanceof ApiError ? error.status : 0
  const message = status === 403 ? t('common.forbiddenBody')
    : status === 404 ? t('tenders.notFound')
      : status === 409 ? t('tenders.changed')
        : t(`tenders.${action}`)
  return (
    <div className="state-panel tender-state">
      <p className="state-panel__title" role="alert">{message}</p>
      {retry && status !== 403 && status !== 404 ? (
        <button className="btn btn--secondary" type="button" onClick={retry}>{t('tenders.retry')}</button>
      ) : null}
    </div>
  )
}

export function TenderStatusBadge({ status }: { status: TenderStatus }) {
  const { t } = useTranslation()
  return <span className={`tender-status tender-status--${status.toLowerCase()}`}>{t(`tenders.status.${status}`)}</span>
}

export function TenderDate({ value }: { value: string }) {
  const { i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  const formatted = new Intl.DateTimeFormat(locale, {
    year: 'numeric', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit', timeZoneName: 'short',
  }).format(new Date(value))
  return <time dateTime={value} dir={direction(locale)}>{formatted}</time>
}

export function DeadlineField({ value, onChange, disabled }: {
  value: string
  onChange: (value: string) => void
  disabled: boolean
}) {
  const { t } = useTranslation()
  const id = useId()
  const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone
  return (
    <div className="form-field tender-deadline">
      <label className="form-field__label" htmlFor={id}>{t('tenders.deadline')}</label>
      <input id={id} type="datetime-local" dir="ltr" className="form-field__input" required
        value={value} onChange={(event) => onChange(event.target.value)} aria-describedby={`${id}-zone`} disabled={disabled} />
      <p id={`${id}-zone`} className="tender-hint">{t('tenders.timeZone', { zone: timeZone })}</p>
      <div className="tender-actions">
        {[2, 4].map((hours) => (
          <button key={hours} type="button" className="btn btn--secondary" disabled={disabled}
            onClick={() => onChange(localDateInput(new Date(Date.now() + hours * 3_600_000)))}>
            {t(`tenders.deadlineShortcut.${hours}`)}
          </button>
        ))}
      </div>
    </div>
  )
}
