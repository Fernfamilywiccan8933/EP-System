import { useId, useState } from 'react'
import { useTranslation } from 'react-i18next'
import type { BidQuote } from '../../api/bidApi'
import type { TechnicalRequirement, TenderRequirements } from '../../api/tenderApi'
import { maxEnvelopeBytes } from '../../api/bidApi'
import { languageFor } from './tenderPresentation'
import { invalidTenderItemField, maximumTenderItems, tenderItemFields, type DraftItem, type DraftRequirements } from './tenderPricing'

const blank: DraftItem = {
  nameEn: '', nameAr: '', quantity: '', unitEn: '', unitAr: '', descriptionEn: '', descriptionAr: '',
}

export function TenderItemFields({ item, onChange, validate = false }: {
  item: DraftItem; onChange: (item: DraftItem) => void; validate?: boolean
}) {
  const { t } = useTranslation()
  const hint = useId()
  return <div className="form-grid">
    {tenderItemFields.map(field => {
      const language = field.endsWith('Ar') ? 'ar' : field.endsWith('En') ? 'en' : undefined
      const invalid = validate && invalidTenderItemField(item, field)
      const id = `${hint}-${field}`
      return <div className="form-field" key={field}>
        <label className="form-field__label" htmlFor={id}>{t(`pricing.${field}`)}</label>
        <input id={id} className="form-field__input" value={item[field] ?? ''} lang={language} dir={language === 'ar' ? 'rtl' : 'ltr'}
          type={field === 'quantity' ? 'number' : 'text'} min={field === 'quantity' ? '0.001' : undefined}
          step={field === 'quantity' ? '0.001' : undefined} maxLength={field.startsWith('description') ? 2000 : field.startsWith('unit') ? 40 : 200}
          aria-invalid={invalid || undefined} aria-describedby={invalid ? `${id}-error` : undefined}
          data-tender-item-field={field} onChange={event => onChange({ ...item, [field]: event.currentTarget.value })} />
        {invalid && <span className="form-card__error" id={`${id}-error`}>
          {t(field === 'quantity' ? 'itemExtraction.quantityRequired' : 'itemExtraction.fieldRequired')}
        </span>}
      </div>
    })}
  </div>
}

export function RequirementsEditor({ draft, onChange, file, onFile, hasPdf, removePdf, onRemove, invalid, disabled }: {
  draft: DraftRequirements; onChange: (draft: DraftRequirements) => void
  file?: File; onFile: (file?: File) => void; hasPdf?: boolean; removePdf: boolean
  onRemove: (value: boolean) => void; invalid: boolean; disabled: boolean
}) {
  const { t, i18n } = useTranslation()
  const id = useId()
  const number = new Intl.NumberFormat(i18n.language)

  return <fieldset className="tender-fieldset" disabled={disabled} aria-describedby={invalid ? id : undefined}>
    <legend>{t('pricing.requirements')}</legend>
    <p>{t('pricing.requirementsHint')}</p>
    {invalid && <p className="form-card__error" role="alert" id={id}>{t('pricing.invalidRequirements')}</p>}
    <div className="form-grid">
      <label className="form-field">{t('evaluation.currency')}
        <input className="form-field__input" dir="ltr" maxLength={3} placeholder="USD" value={draft.currency}
          onChange={event => onChange({ ...draft, currency: event.currentTarget.value.toUpperCase() })} />
      </label>
    </div>
    {draft.items.map((item, index) => <fieldset key={index} className="tender-fieldset">
      <legend>{t('pricing.line', { number: number.format(index + 1) })}</legend>
      <TenderItemFields item={item} onChange={value =>
        onChange({ ...draft, items: draft.items.map((row, position) => position === index ? value : row) })} />
      <button className="btn btn--secondary" type="button"
        onClick={() => onChange({ ...draft, items: draft.items.filter((_, position) => position !== index) })}>
        {t('pricing.removeLine', { number: number.format(index + 1) })}
      </button>
    </fieldset>)}
    <div className="tender-actions">
      <button className="btn btn--secondary" type="button" disabled={draft.items.length >= maximumTenderItems}
        onClick={() => onChange({ ...draft, items: [...draft.items, { ...blank }] })}>{t('pricing.addLine')}</button>
    </div>
    <label className="form-field">{t('pricing.pdf')}
      <input className="form-field__input" type="file" accept=".pdf,application/pdf"
        onChange={event => onFile(event.currentTarget.files?.[0])} />
    </label>
    {file && file.size > maxEnvelopeBytes && <p className="form-card__error" role="alert">{t('pricing.invalidRequirements')}</p>}
    {hasPdf && !file && <label><input type="checkbox" checked={removePdf}
      onChange={event => onRemove(event.currentTarget.checked)} /> {t('pricing.removePdf')}</label>}
  </fieldset>
}

export function RequirementsSummary({ requirements, checklist, download }: {
  requirements?: TenderRequirements | null; checklist?: TechnicalRequirement[] | null; download?: () => Promise<Blob>
}) {
  const { t, i18n } = useTranslation()
  const heading = useId()
  const [downloadState, setDownloadState] = useState<'busy' | 'failed'>()
  const arabic = languageFor(i18n.language) === 'ar'
  const number = new Intl.NumberFormat(i18n.language)
  if (!requirements && !checklist?.length && !download) return null

  async function savePdf() {
    if (!download || downloadState === 'busy') return
    setDownloadState('busy')
    try {
      const url = URL.createObjectURL(await download())
      const link = document.createElement('a')
      link.href = url
      link.download = 'requirements.pdf'
      link.click()
      window.setTimeout(() => URL.revokeObjectURL(url), 1000)
      setDownloadState(undefined)
    } catch {
      setDownloadState('failed')
    }
  }

  return <section className="tender-panel" aria-labelledby={heading}>
    <h2 id={heading}>{t('pricing.requirements')}</h2>
    {requirements && <>
      <p>{t('evaluation.currency')} <bdi>{requirements.currency}</bdi></p>
      <ol className="pricing-lines">
        {requirements.items.map((item, index) => <li key={index}>
          <strong><bdi>{arabic ? item.nameAr : item.nameEn}</bdi></strong>
          {' · '}{number.format(item.quantity)} <bdi>{arabic ? item.unitAr : item.unitEn}</bdi>
          <p className="tender-description"><bdi>{arabic ? item.descriptionAr : item.descriptionEn}</bdi></p>
        </li>)}
      </ol>
    </>}
    {Boolean(checklist?.length) && <div>
      <h3>{t('technicalChecklist.title')}</h3>
      <ol className="pricing-lines">
        {checklist?.map((entry, index) => <li className="tender-description" key={index} dir="auto">
          {entry.requirement}
          {entry.page && entry.quote && <p><strong>{t('technicalChecklist.page', { page: entry.page })}</strong> <q dir="auto">{entry.quote}</q></p>}
        </li>)}
      </ol>
    </div>}
    {download && <button type="button" className="btn btn--secondary" disabled={downloadState === 'busy'}
      onClick={() => void savePdf()}>{t('pricing.downloadPdf')}</button>}
    {downloadState === 'failed' && <p role="alert" className="form-card__error">{t('pricing.downloadFailed')}</p>}
  </section>
}

export function QuoteSummary({ quote, requirements }: { quote: BidQuote; requirements?: TenderRequirements | null }) {
  const { t, i18n } = useTranslation()
  const arabic = languageFor(i18n.language) === 'ar'
  const money = new Intl.NumberFormat(i18n.language, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
  return <div>
    <p><strong>{t('pricing.total')}</strong> <bdi>{money.format(quote.total)} {quote.currency}</bdi></p>
    <details>
      <summary>{t('pricing.breakdown')}</summary>
      <ol className="pricing-lines">
        {quote.lines.map((line, index) => {
          const item = requirements?.items[index]
          return <li key={index}>
            {item && <bdi>{arabic ? item.nameAr : item.nameEn} · </bdi>}
            {t('pricing.unitPrice')} <bdi>{money.format(line.unitPrice)}</bdi>
            {' · '}{t('pricing.lineTotal')} <bdi>{money.format(line.lineTotal)}</bdi>
          </li>
        })}
      </ol>
    </details>
  </div>
}
