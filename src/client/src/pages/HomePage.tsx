import { useTranslation } from 'react-i18next'
import { useAuth } from '../auth/AuthContext'

export function HomePage() {
  const { t } = useTranslation()
  const { user } = useAuth()

  return (
    <section className="page">
      <h1 className="page__title">{t('home.welcome')}</h1>
      <p className="page__lead">{t('app.description')}</p>
      {user ? (
        <p className="page__meta">
          {t('home.signedInAs', { email: user.email })}
        </p>
      ) : null}
      <p className="foundation__badge" role="status">
        {t('app.phaseNotice')}
      </p>
    </section>
  )
}
