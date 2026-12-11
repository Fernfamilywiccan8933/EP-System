import { ApiError } from '../../api/httpClient'
import type { TenderLanguage, TenderTranslation } from '../../api/tenderApi'

export const tenderLanguages = ['en', 'ar'] as const
export const maxTenderTitleLength = 256

export type TranslationText = Pick<TenderTranslation, 'title' | 'description'>
export type DraftText = Record<TenderLanguage, TranslationText>
export type TenderField = `${TenderLanguage}-${keyof TranslationText}` | 'deadline'
export type TenderFieldErrors = Partial<Record<TenderField, string>>

export const tenderFieldOrder: readonly TenderField[] = ['en-title', 'en-description', 'ar-title', 'ar-description', 'deadline']

export function translationReady(text: TranslationText | undefined): boolean {
  const title = text?.title.trim()
  return Boolean(title && title.length <= maxTenderTitleLength && text?.description.trim())
}

export function validateDraftText(text: DraftText, original: DraftText, existing: boolean, preferredLanguage: TenderLanguage) {
  const errors: TenderFieldErrors = {}
  const translations: TenderTranslation[] = []
  for (const language of tenderLanguages) {
    const before = original[language]
    const title = text[language].title.trim()
    const description = text[language].description.trim()
    if (!title && !description && !before.title && !before.description) continue

    if (!title) errors[`${language}-title`] = 'titleRequired'
    else if (title.length > maxTenderTitleLength) errors[`${language}-title`] = 'titleTooLong'
    if (!description) errors[`${language}-description`] = 'descriptionRequired'
    if (title && description && (title !== before.title || description !== before.description)) {
      translations.push({ language, title, description })
    }
  }

  if (!existing && translations.length === 0 && Object.keys(errors).length === 0) {
    errors[`${preferredLanguage}-title`] = 'translationRequired'
  }

  return { errors, translations }
}

export function tenderApiFieldErrors(error: unknown, translations: TenderTranslation[] = []): TenderFieldErrors {
  const errors: TenderFieldErrors = {}
  if (!(error instanceof ApiError) || error.status !== 400 || !error.problem?.errors) return errors

  for (const key of Object.keys(error.problem.errors)) {
    if (/^(\$\.)?submissionDeadlineUtc$/i.test(key)) {
      errors.deadline = 'futureDeadline'
      continue
    }

    const match = /^(?:\$\.)?translations\[(\d+)\]\.(title|description)$/i.exec(key)
    if (!match) continue
    const translation = translations[Number(match[1])]
    if (!translation) continue
    if (match[2].toLowerCase() === 'title') errors[`${translation.language}-title`] = 'titleRejected'
    else errors[`${translation.language}-description`] = 'descriptionRequired'
  }
  return errors
}
