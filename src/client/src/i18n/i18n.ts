import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'
import arTranslation from './locales/ar/translation.json'
import enTranslation from './locales/en/translation.json'

export const LOCALE_STORAGE_KEY = 'eprocurement.locale'
export type AppLocale = 'en' | 'ar'

const resources = {
  en: { translation: enTranslation },
  ar: { translation: arTranslation },
} as const

function readStoredLocale(): AppLocale {
  const stored = localStorage.getItem(LOCALE_STORAGE_KEY)
  if (stored === 'ar' || stored === 'en') {
    return stored
  }
  return 'en'
}

export function applyDocumentDirection(locale: AppLocale): void {
  const dir = locale === 'ar' ? 'rtl' : 'ltr'
  document.documentElement.lang = locale
  document.documentElement.dir = dir
}

export function initI18n(): typeof i18n {
  const initialLocale = readStoredLocale()
  applyDocumentDirection(initialLocale)

  if (!i18n.isInitialized) {
    void i18n.use(initReactI18next).init({
      resources,
      lng: initialLocale,
      fallbackLng: 'en',
      interpolation: { escapeValue: false },
    })
  } else {
    void i18n.changeLanguage(initialLocale)
  }

  return i18n
}

export async function changeAppLocale(locale: AppLocale): Promise<void> {
  localStorage.setItem(LOCALE_STORAGE_KEY, locale)
  applyDocumentDirection(locale)
  await i18n.changeLanguage(locale)
}

const i18nInstance = initI18n()

export default i18nInstance
