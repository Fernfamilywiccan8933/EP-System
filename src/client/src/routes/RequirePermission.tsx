import type { ReactNode } from 'react'
import { useAuth } from '../auth/AuthContext'
import { ForbiddenPanel } from '../components/ForbiddenPanel'

type RequirePermissionProps = {
  check: (permissions: readonly string[]) => boolean
  children: ReactNode
}

export function RequirePermission({ check, children }: RequirePermissionProps) {
  const { capabilities } = useAuth()
  const permissions = capabilities?.permissions ?? []

  if (!check(permissions)) {
    return <ForbiddenPanel />
  }

  return children
}
