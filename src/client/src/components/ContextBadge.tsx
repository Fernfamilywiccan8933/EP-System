import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { useActiveOrganization } from '../auth/organizations'

export function ContextBadge() {
  const { t, i18n } = useTranslation()
  const { user, needsContextSelection } = useAuth()
  const organization = useActiveOrganization(i18n.language)

  if (!user) {
    return null
  }

  if (organization) {
    const label = t(organization.kind === 'entity' ? 'context.activeEntity' : 'context.activeSupplier', {
      name: organization.name,
    })
    return (
      <Link
        className="context-badge context-badge--link"
        to="/context"
        aria-label={t('context.changeActiveOrganization', { organization: label })}
      >
        {label}
      </Link>
    )
  }

  if (needsContextSelection) {
    return (
      <Link className="context-badge context-badge--link" to="/context">
        {t('context.noneSelected')}
      </Link>
    )
  }

  return (
    <span className="context-badge context-badge--muted">{t('context.platformOnly')}</span>
  )
}
