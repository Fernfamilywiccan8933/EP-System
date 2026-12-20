import { Navigate, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { LoadingPanel } from '../components/LoadingPanel'
import { destinationLink } from './returnDestination'

export function RequireAuth() {
  const { status, needsContextSelection } = useAuth()
  const location = useLocation()

  if (status === 'loading') {
    return <LoadingPanel />
  }

  if (status === 'signedOut') {
    return <Navigate to="/login" replace />
  }

  if (status === 'anonymous') {
    return <Navigate to={destinationLink('/login', location)} replace />
  }

  if (needsContextSelection && /^\/(?:entity|supplier)(?:\/|$)/i.test(location.pathname)) {
    return <Navigate to={destinationLink('/context', location)} replace />
  }

  return <Outlet />
}
