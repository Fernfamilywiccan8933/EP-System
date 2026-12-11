import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router-dom'
import {
  createTender, updateTender, type EntityTender, type TenderLanguage, type TenderTranslation,
} from '../../api/tenderApi'
import { DeadlineField, TenderError } from './TenderElements'
import { direction, localDateInput, validFutureDeadline } from './tenderPresentation'

const languages = ['en', 'ar'] as const
const maxTitleLength = 256
type Text = Omit<TenderTranslation, 'language'>
type DraftText = Record<TenderLanguage, Text>

function initialText(tender?: EntityTender): DraftText {
  const text: DraftText = { en: { title: '', description: '' }, ar: { title: '', description: '' } }
  for (const translation of tender?.translations ?? []) {
    text[translation.language] = { title: translation.title, description: translation.description }
  }
  return text
}

export function TenderDraftForm({ entityId, tender }: { entityId: string; tender?: EntityTender }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const original = initialText(tender)
  const originalDeadline = tender ? localDateInput(new Date(tender.submissionDeadlineUtc)) : ''
  const [text, setText] = useState(() => initialText(tender))
  const [deadline, setDeadline] = useState(originalDeadline)
  const [saving, setSaving] = useState(false)
  const [message, setMessage] = useState<string | null>(null)
  const [error, setError] = useState<unknown>(null)
  const backPath = tender ? `/entity/tenders/${tender.id}` : '/entity/tenders'

  function changeText(language: TenderLanguage, field: keyof Text, value: string) {
    setText((previous) => ({ ...previous, [language]: { ...previous[language], [field]: value } }))
  }

  async function save(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (saving) return
    setMessage(null)
    setError(null)

    const translations: TenderTranslation[] = []
    for (const language of languages) {
      const { title, description } = text[language]
      const normalized = { title: title.trim(), description: description.trim() }
      const before = original[language]
      if ((!normalized.title || !normalized.description) && (normalized.title || normalized.description || before.title)) {
        setMessage('completeTranslation')
        return
      }
      if (normalized.title && (normalized.title !== before.title || normalized.description !== before.description)) {
        translations.push({ language, ...normalized })
      }
    }

    const deadlineChanged = !tender || deadline !== originalDeadline
    const submissionDeadlineUtc = deadlineChanged ? validFutureDeadline(deadline) : undefined
    if (deadlineChanged && !submissionDeadlineUtc) {
      setMessage('futureDeadline')
      return
    }
    if (!tender && translations.length === 0) {
      setMessage('translationRequired')
      return
    }
    if (!deadlineChanged && translations.length === 0) {
      setMessage('nothingToSave')
      return
    }

    setSaving(true)
    try {
      const draft = { submissionDeadlineUtc, translations: translations.length ? translations : undefined }
      const saved = tender ? await updateTender(entityId, tender.id, draft) : await createTender(entityId, draft)
      navigate(`/entity/tenders/${saved.id}`, { replace: true })
    } catch (failure) {
      setError(failure)
    } finally {
      setSaving(false)
    }
  }

  return (
    <section className="page tender-page">
      <Link className="tender-back" to={backPath}>{t(tender ? 'tenders.backToTender' : 'tenders.backToList')}</Link>
      <h1 className="page__title">{t(tender ? 'tenders.edit' : 'tenders.create')}</h1>
      <p className="page__lead">{t('tenders.draftHint')}</p>
      <form className="tender-form" noValidate onSubmit={(event) => { void save(event) }}>
        <div className="tender-translations">
          {languages.map((language) => (
            <fieldset key={language} className="tender-fieldset" disabled={saving}>
              <legend>{t(`tenders.languages.${language}`)}</legend>
              <div className="form-field">
                <label className="form-field__label" htmlFor={`tender-title-${language}`}>{t(`tenders.titleLabel.${language}`)}</label>
                <input id={`tender-title-${language}`} className="form-field__input" lang={language} dir={direction(language)}
                  maxLength={maxTitleLength} value={text[language].title}
                  onChange={(event) => changeText(language, 'title', event.target.value)} />
              </div>
              <div className="form-field">
                <label className="form-field__label" htmlFor={`tender-description-${language}`}>{t(`tenders.descriptionLabel.${language}`)}</label>
                <textarea id={`tender-description-${language}`} className="form-field__input" lang={language} dir={direction(language)}
                  rows={5} value={text[language].description} onChange={(event) => changeText(language, 'description', event.target.value)} />
              </div>
            </fieldset>
          ))}
        </div>
        <DeadlineField value={deadline} onChange={setDeadline} disabled={saving} />
        {message ? <p className="form-card__error" role="alert">{t(`tenders.${message}`)}</p> : null}
        {error ? <TenderError error={error} action="saveFailed" /> : null}
        <div className="tender-actions">
          <button type="submit" className="btn btn--primary" disabled={saving}>
            {saving ? t('common.loading') : t('tenders.saveDraft')}
          </button>
          <Link to={backPath} className="tender-back">{t('tenders.cancel')}</Link>
        </div>
      </form>
    </section>
  )
}
