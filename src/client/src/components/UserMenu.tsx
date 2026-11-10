import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'

export function UserMenu() {
  const { t } = useTranslation()
  const { user, logout } = useAuth()
  const navigate = useNavigate()
  const [busy, setBusy] = useState(false)

  if (!user) {
    return null
  }

  const handleLogout = async () => {
    setBusy(true)
    try {
      await logout()
      navigate('/login', { replace: true })
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="user-menu">
      <span className="user-menu__email">{user.email}</span>
      <button
        type="button"
        className="btn btn--secondary"
        onClick={() => void handleLogout()}
        disabled={busy}
      >
        {t('auth.logout')}
      </button>
    </div>
  )
}
