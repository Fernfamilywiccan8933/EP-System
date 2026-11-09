import { useTranslation } from 'react-i18next'
import { changeAppLocale, type AppLocale } from '../i18n/i18n'

export function LanguageSwitcher() {
  const { i18n, t } = useTranslation()
  const current = i18n.language === 'ar' ? 'ar' : 'en'

  const setLocale = async (locale: AppLocale) => {
    if (locale !== current) {
      await changeAppLocale(locale)
    }
  }

  return (
    <div className="language-switcher" role="group" aria-label={t('language.label')}>
      <span className="language-switcher__label">{t('language.label')}</span>
      <button
        type="button"
        className={`language-switcher__btn${current === 'en' ? ' language-switcher__btn--active' : ''}`}
        onClick={() => void setLocale('en')}
        aria-pressed={current === 'en'}
      >
        {t('language.english')}
      </button>
      <button
        type="button"
        className={`language-switcher__btn${current === 'ar' ? ' language-switcher__btn--active' : ''}`}
        onClick={() => void setLocale('ar')}
        aria-pressed={current === 'ar'}
      >
        {t('language.arabic')}
      </button>
    </div>
  )
}
