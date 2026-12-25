import { BookOpen, CalendarDays } from 'lucide-react'
import { useCallback, useEffect, useId, useRef, useState, type ChangeEvent, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useBlocker, useNavigate, useSearchParams } from 'react-router-dom'
import {
  createTender, encodeRequirementsPdf, updateTender, type EntityTender, type TenderLanguage,
} from '../../api/tenderApi'
import { DeadlineField, TenderError, TenderFieldError, TenderReadiness } from './TenderElements'
import { direction, languageFor, localDateInput, validFutureDeadline } from './tenderPresentation'
import { maxTenderTitleLength, tenderApiFieldErrors, tenderLanguages, translationReady, validateDraftText,
  type DraftText, type TranslationText } from './tenderValidation'
import { RequirementsEditor } from './TenderRequirements'
import { initialRequirements, invalidTenderItemField, maximumTenderItems, tenderItemFields, weightInHundredths } from './tenderPricing'
import { maxEnvelopeBytes } from '../../api/bidApi'
import { useTenderClock } from './useTenderClock'
import { useTenderFieldFeedback } from './useTenderFieldFeedback'
import { TechnicalChecklistEditor, type ChecklistReview } from './TechnicalChecklistEditor'
import { TenderItemExtraction } from './TenderItemExtraction'

const textFields = ['title', 'description'] as const

function initialText(tender?: EntityTender): DraftText {
  const text: DraftText = { en: { title: '', description: '' }, ar: { title: '', description: '' } }
  for (const translation of tender?.translations ?? []) {
    text[translation.language] = { title: translation.title, description: translation.description }
  }
  return text
}

export function TenderDraftForm({ entityId, tender }: { entityId: string; tender?: EntityTender }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  const [query] = useSearchParams()
  const formId = useId()
  const now = useTenderClock()
  const { errors, form, focusField, showErrors, clearError } = useTenderFieldFeedback()
  const original = initialText(tender)
  const originalDeadline = tender ? localDateInput(new Date(tender.submissionDeadlineUtc)) : ''
  const [text, setText] = useState(() => initialText(tender))
  const [deadline, setDeadline] = useState(originalDeadline)
  const [requirements, setRequirements] = useState(() => initialRequirements(tender?.requirements))
  const originalWeight = tender?.technicalWeight ?? tender?.requirements?.technicalWeight ?? 60
  const originalFinancialWeight = String(Math.round((100 - originalWeight) * 100) / 100)
  const [technical, setTechnical] = useState(String(originalWeight))
  const [financial, setFinancial] = useState(originalFinancialWeight)
  const [weightError, setWeightError] = useState<'range' | 'total'>()
  const [pdf, setPdf] = useState<File>()
  const [removePdf, setRemovePdf] = useState(false)
  const [checklist, setChecklist] = useState<ChecklistReview>()
  const [checklistInvalid, setChecklistInvalid] = useState(false)
  const [pdfRevision, setPdfRevision] = useState(0)
  const [requirementsError, setRequirementsError] = useState(false)
  const requirementsChanged = JSON.stringify(requirements) !== JSON.stringify(initialRequirements(tender?.requirements))
  const weightsChanged = technical !== String(originalWeight) || financial !== originalFinancialWeight
  const procurementChanged = requirementsChanged || weightsChanged || Boolean(pdf) || removePdf || Boolean(checklist)
  const [saving, setSaving] = useState(false)
  const [unchanged, setUnchanged] = useState(false)
  const [error, setError] = useState<unknown>(null)
  const backPath = tender ? `/entity/tenders/${tender.id}` : '/entity/tenders'
  const returnQuery = new URLSearchParams(query)
  returnQuery.delete('language')
  const returnSearch = returnQuery.toString()
  const back = { pathname: backPath, search: returnSearch }

  const dirty = procurementChanged || deadline !== originalDeadline || tenderLanguages.some((language) =>
    textFields.some((field) => text[language][field] !== original[language][field]))
  const savedDraft = useRef(false)
  const blocker = useBlocker(useCallback(() => dirty && !savedDraft.current, [dirty]))
  const dialog = useRef<HTMLDialogElement>(null)
  const blocked = blocker.state === 'blocked'

  useEffect(() => {
    const element = dialog.current
    if (blocked && !element?.open) element?.showModal()
    if (!blocked && element?.open) element.close()
  }, [blocked])

  useEffect(() => {
    if (!dirty) return
    function warn(event: BeforeUnloadEvent) {
      if (savedDraft.current) return
      event.preventDefault()
      event.returnValue = true
    }
    window.addEventListener('beforeunload', warn)
    return () => window.removeEventListener('beforeunload', warn)
  }, [dirty])

  const requestedLanguage = query.get('language')
  useEffect(() => {
    if (requestedLanguage === 'en' || requestedLanguage === 'ar') focusField(`${requestedLanguage}-title`)
  }, [focusField, requestedLanguage])

  function changeText(language: TenderLanguage, field: keyof TranslationText, value: string) {
    setText((previous) => ({ ...previous, [language]: { ...previous[language], [field]: value } }))
    clearError(`${language}-${field}`)
    setUnchanged(false)
  }

  function changeDeadline(value: string) {
    setDeadline(value)
    clearError('deadline')
    setUnchanged(false)
  }

  const ready = {
    en: translationReady(text.en) && !errors['en-title'] && !errors['en-description'],
    ar: translationReady(text.ar) && !errors['ar-title'] && !errors['ar-description'],
    deadline: !errors.deadline && (tender && deadline === originalDeadline
      ? Date.parse(tender.submissionDeadlineUtc) > now
      : Boolean(validFutureDeadline(deadline, now))),
  }

  function translationAction(language: TenderLanguage) {
    const titleNeedsAttention = !text[language].title.trim() || errors[`${language}-title`]
    return <button className="btn btn--secondary" type="button" disabled={saving}
      onClick={() => focusField(titleNeedsAttention ? `${language}-title` : `${language}-description`)}>
      {t(`tenders.readiness.add.${language}`)}
    </button>
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving) return
    setUnchanged(false)
    setError(null)
    setRequirementsError(false)
    const { errors: invalid, translations } = validateDraftText(text, original, Boolean(tender), languageFor(i18n.language))
    const deadlineChanged = !tender || deadline !== originalDeadline
    const submissionDeadlineUtc = deadlineChanged ? validFutureDeadline(deadline) : undefined
    if (deadlineChanged && !submissionDeadlineUtc) invalid.deadline = 'futureDeadline'
    showErrors(invalid)
    if (Object.keys(invalid).length) return
    const technicalWeight = weightInHundredths(technical)
    const financialWeight = weightInHundredths(financial)
    if (technicalWeight === undefined || financialWeight === undefined || technicalWeight + financialWeight !== 10_000) {
      setWeightError(technicalWeight === undefined || financialWeight === undefined ? 'range' : 'total')
      form.current?.querySelector<HTMLInputElement>(
        technicalWeight !== undefined && financialWeight === undefined ? '[name="financialWeight"]' : '[name="technicalWeight"]',
      )?.focus()
      return
    }
    const invalidRequirements = (requirementsChanged && (!/^[A-Z]{3}$/.test(requirements.currency)
      || !requirements.items.length || requirements.items.length > maximumTenderItems
      || requirements.items.some(item => tenderItemFields.some(field => invalidTenderItemField(item, field)))))
      || Boolean(pdf && (pdf.size > maxEnvelopeBytes || !pdf.name.toLowerCase().endsWith('.pdf')))
    if (invalidRequirements) {
      setRequirementsError(true)
      form.current?.querySelector<HTMLElement>('[data-pricing-editor] input')?.focus()
      return
    }
    if (checklist && !checklist.confirmed) {
      setChecklistInvalid(true)
      form.current?.querySelector<HTMLElement>('[data-checklist-editor] textarea, [data-checklist-editor] button')?.focus()
      return
    }
    if (!deadlineChanged && translations.length === 0 && !procurementChanged) {
      setUnchanged(true)
      return
    }

    setSaving(true)
    try {
      const requirementsPdf = pdf ? await encodeRequirementsPdf(pdf) : undefined
      const draft = {
        submissionDeadlineUtc, translations: translations.length ? translations : undefined,
        requireItemizedQuote: !tender || undefined,
        technicalWeight: weightsChanged ? technicalWeight / 100 : undefined,
        requirements: requirementsChanged ? { ...requirements, technicalWeight: technicalWeight / 100,
          items: requirements.items.map(item => ({ ...item, quantity: Number(item.quantity) })),
        } : undefined,
        requirementsPdf, removeRequirementsPdf: removePdf || undefined,
        confirmTechnicalChecklist: checklist?.confirmed ? {
          pdfVersion: checklist.pdfVersion,
          entries: checklist.entries.map(({ requirement, page, quote }) => ({ requirement, page, quote })),
        } : undefined,
      }
      const saved = tender ? await updateTender(entityId, tender.id, draft) : await createTender(entityId, draft)
      savedDraft.current = true
      navigate({ pathname: `/entity/tenders/${saved.id}`, search: returnSearch }, { replace: true })
    } catch (failure) {
      const invalid = tenderApiFieldErrors(failure, translations)
      if (Object.keys(invalid).length) showErrors(invalid)
      else setError(failure)
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="page tender-page">
      <Link className="tender-back" to={back}>
        {t(tender ? 'tenders.backToTender' : 'tenders.backToList')}
      </Link>
      <h1 className="page__title">{t(tender ? 'tenders.edit' : 'tenders.create')}</h1>
      <p className="page__lead">{t('tenders.draftHint')}</p>
      <form ref={form} className="tender-form editor" noValidate onSubmit={(event) => { void save(event) }}>
        <div className="panel information">
          <h2><BookOpen size={17} />{t('command.information')}</h2>
          {tenderLanguages.map((language) => (
            <fieldset key={language} dir={direction(language)} className="tender-fieldset" disabled={saving}>
              <legend>{t(`tenders.languages.${language}`)}</legend>
              {textFields.map((field) => {
                const name = `${language}-${field}` as const
                const id = `${formId}-${name}`
                const error = errors[name]
                const inputProps = { id, name, className: 'form-field__input', lang: language, dir: direction(language),
                  value: text[language][field], 'aria-invalid': error ? true : undefined,
                  'aria-describedby': error ? `${id}-error` : undefined,
                  onChange: (event: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => changeText(language, field, event.target.value),
                }
                return (
                  <div className="form-field" key={field}>
                    <label className="form-field__label" htmlFor={id}>{t(`tenders.${field}Label.${language}`)}</label>
                    {field === 'title' ? <input {...inputProps} maxLength={maxTenderTitleLength} /> : <textarea {...inputProps} rows={3} />}
                    <TenderFieldError id={`${id}-error`} error={error} />
                  </div>
                )
              })}
            </fieldset>
          ))}
          <fieldset className="tender-fieldset" disabled={saving}>
            <legend>{t('pricing.split')}</legend>
            <p id={`${formId}-weight-hint`}>{t('pricing.weightHint')}</p>
            <div className="form-grid">
              {([
                ['technicalWeight', technical, setTechnical],
                ['financialWeight', financial, setFinancial],
              ] as const).map(([name, value, setValue]) => {
                const invalid = weightError === 'total' || (weightError === 'range' && weightInHundredths(value) === undefined)
                return <label className="form-field" key={name}>{t(`pricing.${name}`)}
                  <input className="form-field__input" name={name} dir="ltr" inputMode="decimal" value={value}
                    aria-invalid={invalid || undefined}
                    aria-describedby={`${formId}-weight-hint${invalid ? ` ${formId}-weight-error` : ''}`}
                    onChange={event => { setValue(event.currentTarget.value); setWeightError(undefined); setUnchanged(false) }} />
                </label>
              })}
            </div>
            {weightError && <p className="form-card__error" id={`${formId}-weight-error`} role="alert">
              {t(weightError === 'range' ? 'pricing.weightRange' : 'pricing.weightTotal')}
            </p>}
          </fieldset>
          <div data-pricing-editor>
            <RequirementsEditor draft={requirements} onChange={value => { setRequirements(value); setRequirementsError(false) }}
              file={pdf} onFile={value => {
                setPdf(value)
                setRemovePdf(false)
                setRequirementsError(false)
                setChecklist(undefined)
                setChecklistInvalid(false)
                setPdfRevision(revision => revision + 1)
              }}
              hasPdf={tender?.hasRequirementsPdf} removePdf={removePdf} onRemove={value => {
                setRemovePdf(value)
                setChecklist(undefined)
                setChecklistInvalid(false)
              }}
              disabled={saving} invalid={requirementsError} />
            {!removePdf && (pdf || tender?.hasRequirementsPdf) && <TenderItemExtraction
              key={`items-${pdfRevision}`} entityId={entityId} tenderId={tender?.id} file={pdf}
              capacity={maximumTenderItems - requirements.items.length} disabled={saving}
              onAdd={items => {
                setRequirements(current => ({ ...current, items: [...current.items, ...items] }))
                setRequirementsError(false)
                setUnchanged(false)
              }} />}
            {!removePdf && (pdf || tender?.hasRequirementsPdf) && <TechnicalChecklistEditor
              key={`checklist-${pdfRevision}`} entityId={entityId} tenderId={tender?.id} file={pdf}
              saved={pdf ? undefined : tender?.technicalChecklist} savedVersion={pdf ? undefined : tender?.requirementsPdfVersion}
              needsReview={tender?.technicalChecklistNeedsReview || Boolean(pdf && tender?.technicalChecklist?.length)}
              review={checklist} invalid={checklistInvalid} disabled={saving}
              onChange={value => { setChecklist(value); setChecklistInvalid(false); setUnchanged(false) }} />}
          </div>
        </div>
        <div className="panel settings">
          <h2><CalendarDays size={17} />{t('command.settings')}</h2>
          <TenderReadiness ready={ready} actions={{ en: translationAction('en'), ar: translationAction('ar'),
            deadline: <button className="btn btn--secondary" type="button" disabled={saving} onClick={() => focusField('deadline')}>
              {t('tenders.readiness.setDeadline')}
            </button>,
          }} />
          <DeadlineField value={deadline} onChange={changeDeadline} disabled={saving} error={errors.deadline} />
          {unchanged ? <p className="tender-hint" role="status">{t('tenders.nothingToSave')}</p> : null}
          {error ? <TenderError error={error} action="saveFailed" /> : null}
          <div className="tender-actions">
            <button type="submit" className="btn btn--primary" disabled={saving}>
              {saving ? t('common.loading') : t('tenders.saveDraft')}
            </button>
            <Link to={back} className="tender-back">{t('tenders.cancel')}</Link>
          </div>
        </div>
      </form>
      <dialog ref={dialog} className="draft-leave-dialog" aria-labelledby={`${formId}-leave-title`}
        aria-describedby={`${formId}-leave-description`} onCancel={(event) => {
          event.preventDefault()
          if (blocker.state === 'blocked') blocker.reset()
        }}>
        <h2 id={`${formId}-leave-title`}>{t('tenders.unsaved.title')}</h2>
        <p id={`${formId}-leave-description`}>{t('tenders.unsaved.description')}</p>
        <div className="tender-actions">
          <button type="button" className="btn btn--primary" onClick={() => blocker.reset?.()}>
            {t('tenders.unsaved.keepEditing')}
          </button>
          <button type="button" className="btn btn--secondary" disabled={saving} onClick={() => blocker.proceed?.()}>
            {t('tenders.unsaved.discard')}
          </button>
        </div>
      </dialog>
    </section>
  )
}
