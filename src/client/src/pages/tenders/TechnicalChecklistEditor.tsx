import { useEffect, useId, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '../../api/httpClient'
import { maxEnvelopeBytes } from '../../api/bidApi'
import { downloadRequirements, extractTechnicalChecklist, type ChecklistExtraction, type TechnicalRequirement } from '../../api/tenderApi'

type ReviewEntry = TechnicalRequirement & { key: number; reason?: string }
export type ChecklistReview = { entries: ReviewEntry[]; pdfVersion?: string | null; confirmed: boolean }

export function TechnicalChecklistEditor({ entityId, tenderId, file, saved, savedVersion, needsReview, review, onChange, disabled, invalid }: {
  entityId: string; tenderId?: string; file?: File; saved?: TechnicalRequirement[] | null
  savedVersion?: string | null; needsReview?: boolean; review?: ChecklistReview
  onChange: (value?: ChecklistReview) => void; disabled: boolean; invalid: boolean
}) {
  const { t } = useTranslation()
  const id = useId()
  const nextKey = useRef(saved?.length ?? 0)
  const pending = useRef<AbortController | undefined>(undefined)
  const [busy, setBusy] = useState(false)
  const [status, setStatus] = useState<ChecklistExtraction>()
  const [error, setError] = useState<'noText' | 'extractFailed'>()
  const rows: ReviewEntry[] = review?.entries ?? saved?.map((entry, key) => ({ ...entry, key })) ?? []
  const confirmed = review?.confirmed ?? Boolean(saved?.length)

  useEffect(() => () => pending.current?.abort(), [])

  function update(entries: ReviewEntry[]) {
    onChange({ entries, pdfVersion: review?.pdfVersion ?? savedVersion, confirmed: false })
  }

  async function extract() {
    if (pending.current || (!file && !tenderId)) return
    const controller = new AbortController()
    pending.current = controller
    setBusy(true)
    setError(undefined)
    setStatus(undefined)
    try {
      const pdf = file ?? await downloadRequirements('entity', entityId, tenderId ?? '', controller.signal)
      const result = await extractTechnicalChecklist(entityId, pdf, controller.signal)
      if (controller.signal.aborted) return
      setStatus(result)
      if (result.suggestions.length) {
        onChange({ entries: result.suggestions.map(item => ({ ...item, key: nextKey.current++ })),
          pdfVersion: result.pdfVersion, confirmed: false })
      }
    } catch (failure) {
      if (!controller.signal.aborted) setError(failure instanceof ApiError && failure.status === 422 ? 'noText' : 'extractFailed')
    } finally {
      pending.current = undefined
      if (!controller.signal.aborted) setBusy(false)
    }
  }

  return <fieldset className="tender-fieldset" disabled={disabled} data-checklist-editor aria-describedby={invalid ? `${id}-error` : undefined}>
    <legend>{t('technicalChecklist.title')}</legend>
    <p>{t('technicalChecklist.hint')}</p>
    {needsReview && !confirmed && <p role="status">{t('technicalChecklist.reconfirm')}</p>}
    <div className="tender-actions">
      <button type="button" className="btn btn--secondary" disabled={busy || Boolean(file && file.size > maxEnvelopeBytes)}
        onClick={() => void extract()}>{t('technicalChecklist.extract')}</button>
      <button type="button" className="btn btn--secondary" disabled={busy || rows.length >= 16}
        onClick={() => update([...rows, { key: nextKey.current++, requirement: '' }])}>{t('technicalChecklist.add')}</button>
    </div>
    {busy && <p role="status">{t('technicalChecklist.extracting')}</p>}
    {error && <p role="alert" className="form-card__error">{t(`technicalChecklist.${error}`)}</p>}
    {status && <div role="status">
      <p>{t('technicalChecklist.coverage', { read: status.pagesRead, count: status.pageCount })}</p>
      {status.partial && <p>{t('technicalChecklist.partial')}</p>}
      {!status.suggestions.length && <p>{t(status.model === 'stub' ? 'technicalChecklist.demo' : 'technicalChecklist.none')}</p>}
    </div>}
    {rows.map((entry, index) => <div className="panel bid-panel" key={entry.key}>
      <label className="form-field">{t('technicalChecklist.requirement', { number: index + 1 })}
        <textarea className="form-field__input" dir="auto" rows={2} maxLength={400} value={entry.requirement}
          disabled={busy} onChange={event => {
            const requirement = event.currentTarget.value
            update(rows.map(row => row.key === entry.key ? { ...row, requirement, reason: undefined } : row))
          }} />
      </label>
      {entry.reason && <p className="tender-description"><strong>{t('technicalChecklist.reason')}</strong> <bdi>{entry.reason}</bdi></p>}
      {entry.page && entry.quote && <p className="tender-description"><strong>{t('technicalChecklist.page', { page: entry.page })}</strong> <q dir="auto">{entry.quote}</q></p>}
      <div><button type="button" className="btn btn--secondary" disabled={busy}
        aria-label={t('technicalChecklist.removeEntry', { number: index + 1 })}
        onClick={() => update(rows.filter(row => row.key !== entry.key))}>{t('technicalChecklist.remove')}</button></div>
    </div>)}
    {(review || rows.length > 0) && <div className="tender-actions">
      {!confirmed && <button type="button" className="btn btn--primary"
        disabled={busy || !rows.length || rows.some(row => !row.requirement.trim())}
        onClick={() => onChange({ entries: rows, pdfVersion: review?.pdfVersion ?? savedVersion, confirmed: true })}>
        {t('technicalChecklist.confirm')}
      </button>}
      {review && <button type="button" className="btn btn--secondary" disabled={busy} onClick={() => onChange()}>
        {t('technicalChecklist.discard')}
      </button>}
    </div>}
    {confirmed && <p role="status">{t(review ? 'technicalChecklist.readyToSave' : 'technicalChecklist.confirmed')}</p>}
    {invalid && <p id={`${id}-error`} className="form-card__error" role="alert">{t('technicalChecklist.confirmBeforeSave')}</p>}
  </fieldset>
}
