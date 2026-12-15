import { useState, type FormEvent } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router-dom'
import { acceptInvitation } from '../api/enrollmentApi'
import { ApiError } from '../api/httpClient'
import { LanguageSwitcher } from '../components/LanguageSwitcher'

export function SignUpPage() {
  const { t } = useTranslation()
  const { hash } = useLocation()
  const token = new URLSearchParams(hash.slice(1)).get('invite')
  const [busy, setBusy] = useState(false)
  const [created, setCreated] = useState(false)
  const [error, setError] = useState('')

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!token || busy) return
    const fields = new FormData(event.currentTarget)
    const password = String(fields.get('password'))
    if (password !== fields.get('confirmPassword')) {
      setError(t('enrollment.mismatch'))
      return
    }

    setError('')
    setBusy(true)
    try {
      await acceptInvitation(token, password)
      window.history.replaceState(window.history.state, '', window.location.pathname)
      setCreated(true)
    } catch (failure) {
      setError(failure instanceof ApiError && failure.message ? failure.message : t('enrollment.failed'))
    } finally {
      setBusy(false)
    }
  }

  return <div className="login-page">
    <header className="login-page__header"><LanguageSwitcher /></header>
    <main className="login-page__main">
      <h1 className="login-page__title">{t('enrollment.signup')}</h1>
      {created ? <p role="status">{t('enrollment.accountCreated')}</p> : token ? (
        <form className="form-card" onSubmit={submit}>
          <p>{t('enrollment.passwordHint')}</p>
          <div className="form-field">
            <label htmlFor="signup-password">{t('auth.password')}</label>
            <input className="form-field__input" id="signup-password" name="password" type="password" required
              autoComplete="new-password" minLength={8} maxLength={128} disabled={busy} />
          </div>
          <div className="form-field">
            <label htmlFor="signup-confirm">{t('enrollment.confirmPassword')}</label>
            <input className="form-field__input" id="signup-confirm" name="confirmPassword" type="password" required
              autoComplete="new-password" minLength={8} maxLength={128} disabled={busy} />
          </div>
          {error && <p className="form-card__error" role="alert">{error}</p>}
          <button className="btn btn--primary" disabled={busy}>{t('enrollment.signup')}</button>
        </form>
      ) : <p>{t('enrollment.needsInvite')}</p>}
      <Link to="/login">{t('auth.signIn')}</Link>
    </main>
  </div>
}
