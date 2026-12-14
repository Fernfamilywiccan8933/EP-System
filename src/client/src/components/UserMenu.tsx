import { LogOut } from 'lucide-react'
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
      <b className="avatar" aria-hidden title={user.email}>{user.email.slice(0, 2).toUpperCase()}</b>
      <span dir="ltr" className="user-menu__email" title={user.email}>{user.email}</span>
      <button
        type="button"
        aria-label={t('auth.logout')} title={t('auth.logout')}
        onClick={() => void handleLogout()}
        disabled={busy}
      >
        <LogOut size={17} className="forward" />
      </button>
    </div>
  )
}
