import { useTranslation } from 'react-i18next'
import { useAuth } from '../auth/AuthContext'
import { useActiveOrganization } from '../auth/organizations'

export function ContextBadge() {
  const { t, i18n } = useTranslation()
  const { user, capabilities } = useAuth()
  const organization = useActiveOrganization(i18n.language)

  if (!user) {
    return null
  }

  if (organization) {
    const label = t(organization.kind === 'entity' ? 'context.activeEntity' : 'context.activeSupplier', {
      name: organization.name,
    })
    return <span className="context-badge">{label}</span>
  }

  return (
    <span className="context-badge context-badge--muted">
      {t(capabilities?.permissions.length ? 'context.platformOnly' : 'context.noOrganization')}
    </span>
  )
}
