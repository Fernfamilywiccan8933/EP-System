import type { TenderLanguage, TenderTitle } from '../../api/tenderApi'

export function languageFor(locale: string): TenderLanguage {
  return locale.startsWith('ar') ? 'ar' : 'en'
}

export function translated<T extends TenderTitle>(items: T[], language: TenderLanguage): T | undefined {
  return items.find((item) => item.language === language) ?? items[0]
}

export function direction(language: TenderLanguage): 'rtl' | 'ltr' {
  return language === 'ar' ? 'rtl' : 'ltr'
}

export function localDateInput(date: Date): string {
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}

export function validFutureDeadline(local: string, now = Date.now()): string | undefined {
  const date = new Date(local)
  return Number.isFinite(date.getTime()) && date.getTime() > now && localDateInput(date) === local
    ? date.toISOString()
    : undefined
}
