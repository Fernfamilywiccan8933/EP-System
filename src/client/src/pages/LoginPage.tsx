import { type FormEvent, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Navigate, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '../api/httpClient'
import { useAuth } from '../auth/AuthContext'
import { LanguageSwitcher } from '../components/LanguageSwitcher'
import { LoadingPanel } from '../components/LoadingPanel'

type LocationState = { from?: { pathname: string } }

export function LoginPage() {
  const { t } = useTranslation()
  const { status, login, needsContextSelection } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [submitting, setSubmitting] = useState(false)

  if (status === 'loading') {
    return <LoadingPanel />
  }

  if (status === 'authenticated') {
    const from = (location.state as LocationState | null)?.from?.pathname
    if (needsContextSelection) {
      return <Navigate to="/context" replace />
    }
    return <Navigate to={from ?? '/'} replace />
  }

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError(null)
    setSubmitting(true)
    try {
      const { needsContext } = await login(email.trim(), password)
      if (needsContext) {
        navigate('/context', { replace: true })
      } else {
        const from = (location.state as LocationState | null)?.from?.pathname
        navigate(from ?? '/', { replace: true })
      }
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
        <h1 className="login-page__title">{t('app.title')}</h1>
        <p className="login-page__subtitle">{t('auth.signInSubtitle')}</p>
        <form className="form-card" onSubmit={(e) => void handleSubmit(e)}>
          <div className="form-field">
            <label className="form-field__label" htmlFor="login-email">
              {t('auth.email')}
            </label>
            <input
              id="login-email"
              name="email"
              type="email"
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
      </main>
    </div>
  )
}
