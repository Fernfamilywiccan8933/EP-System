import { Link } from 'react-router-dom'
import { Activity } from 'lucide-react'
import { type FormEvent, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, useLocation } from 'react-router-dom'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { LanguageSwitcher } from '../components/LanguageSwitcher'
import { LoadingPanel } from '../components/LoadingPanel'
import { destinationLink, isOrganizationPicker, returnDestination } from '../routes/returnDestination'

export function LoginPage() {
  const { t } = useTranslation()
  const { status, login, needsContextSelection } = useAuth()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  if (status === 'loading') {
    return <LoadingPanel />
  }

  if (status === 'authenticated') {
    const destination = returnDestination(location.search)
    if (needsContextSelection && destination && destination.pathname !== '/' && !isOrganizationPicker(destination.pathname)) {
      return <Navigate to={destinationLink('/context', destination)} replace />
    }
    return <Navigate to={destination ?? '/'} replace />
  }

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      await login(email.trim(), password)
    } catch (err) {
      if (err instanceof ApiError) {
        setError(err.message)
      } else {
        setError(t('auth.loginFailed'))
      }
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <div className="login-page">
      <header className="login-page__header">
        <LanguageSwitcher />
      </header>
      <main className="login-page__main">
        <Activity size={38} aria-hidden />
        <h1 className="login-page__title" data-browser-title={t('auth.signIn')}>{t('app.title')}</h1>
        <p className="login-page__subtitle">{t('auth.signInSubtitle')}</p>
        <form className="form-card" onSubmit={(e) => void handleSubmit(e)}>
          <div className="form-field">
            <label className="form-field__label" htmlFor="login-email">
              {t('auth.email')}
            </label>
            <input
              id="login-email"
              name="email"
              type="email" dir="ltr"
              autoComplete="username"
              className="form-field__input"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </div>
          <div className="form-field">
            <label className="form-field__label" htmlFor="login-password">
              {t('auth.password')}
            </label>
            <input
              id="login-password"
              name="password"
              type="password"
              autoComplete="current-password"
              className="form-field__input"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              required
            />
          </div>
          {error ? (
            <p className="form-card__error" role="alert">
              {error}
            </p>
          ) : null}
          <button type="submit" className="btn btn--primary" disabled={submitting}>
            {submitting ? t('auth.signingIn') : t('auth.signIn')}
          </button>
        </form>
        <Link to="/signup">{t('enrollment.signup')}</Link>
      </main>
    </div>
  )
}
