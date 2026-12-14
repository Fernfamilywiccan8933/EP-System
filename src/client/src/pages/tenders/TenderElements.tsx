import { useId, type ReactNode } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../api/httpClient'
import type { SupplierTenderAvailability, TenderLanguage, TenderStatus } from '../../api/tenderApi'
import { direction, languageFor, localDateInput } from './tenderPresentation'
import { maxTenderTitleLength, tenderLanguages } from './tenderValidation'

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
        <button className="btn btn--secondary" type="button" onClick={retry}>{t('common.retry')}</button>
      ) : null}
    </div>
  )
}

export function TenderStatusBadge({ status }: { status: TenderStatus }) {
  const { t } = useTranslation()
  return <span className={`tender-status tender-status--${status.toLowerCase()}`}>{t(`tenders.status.${status}`)}</span>
}

export function SupplierTenderStatus({ deadline, now }: { deadline: string; now: number }) {
  const { t } = useTranslation()
  const status: SupplierTenderAvailability = Date.parse(deadline) > now ? 'Open' : 'Closed'
  return <span className={`tender-status tender-status--${status.toLowerCase()}`}>{t(`tenders.availability.${status}`)}</span>
}

export function TenderDate({ value, exact = false }: { value: string; exact?: boolean }) {
  const { i18n } = useTranslation()
  const locale = languageFor(i18n.language)
  const formatted = new Intl.DateTimeFormat(locale, {
    year: 'numeric', month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit',
    second: exact ? '2-digit' : undefined, timeZoneName: 'short',
  }).format(new Date(value))
  return <time dateTime={value} dir={direction(locale)}>{formatted}</time>
}

type ReadinessItem = TenderLanguage | 'deadline'

export function TenderReadiness({ ready, actions }: {
  ready: Record<ReadinessItem, boolean>
  actions?: Partial<Record<ReadinessItem, ReactNode>>
}) {
  const { t } = useTranslation()
  const headingId = useId()
  return (
    <section className="tender-readiness" aria-labelledby={headingId}>
      <h2 id={headingId}>{t('tenders.readiness.heading')}</h2>
      <ul className="tender-readiness__list">
        {([...tenderLanguages, 'deadline'] as const).map((item) => (
          <li className="tender-readiness__item" key={item}>
            <span className="tender-readiness__label">{t(item === 'deadline' ? 'tenders.deadline' : `tenders.languages.${item}`)}</span>
            <span className={`tender-readiness__status${ready[item] ? ' tender-readiness__status--ready' : ''}`}>
              {t(ready[item] ? 'tenders.readiness.ready' : 'tenders.readiness.incomplete')}
            </span>
            {!ready[item] ? actions?.[item] : null}
          </li>
        ))}
      </ul>
    </section>
  )
}

export function TenderFieldError({ id, error }: { id: string; error?: string }) {
  const { t } = useTranslation()
  return error ? <p id={id} className="form-card__error tender-field-error">{t(`tenders.${error}`, { limit: maxTenderTitleLength })}</p> : null
}

export function DeadlineField({ value, onChange, disabled, error }: {
  value: string
  onChange: (value: string) => void
  disabled: boolean
  error?: string
}) {
  const { t } = useTranslation()
  const id = useId()
  const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone
  return (
    <div className="form-field tender-deadline">
      <label className="form-field__label" htmlFor={id}>{t('tenders.deadline')}</label>
      <input id={id} name="deadline" type="datetime-local" dir="ltr" className="form-field__input" required
        value={value} onChange={(event) => onChange(event.target.value)} aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${id}-zone ${id}-error` : `${id}-zone`} disabled={disabled} />
      <TenderFieldError id={`${id}-error`} error={error} />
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
