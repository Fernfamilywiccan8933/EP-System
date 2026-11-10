import { useTranslation } from 'react-i18next'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'

export function ContextBadge() {
  const { t, i18n } = useTranslation()
  const { user, entityMemberships, supplierMemberships } = useAuth()

  if (!user) {
    return null
  }

  if (user.activeGovernmentEntityId) {
    const entity = entityMemberships.find(
      (item) => item.governmentEntityId === user.activeGovernmentEntityId,
    )
    const name =
      i18n.language === 'ar'
        ? (entity?.nameAr ?? entity?.nameEn)
        : (entity?.nameEn ?? entity?.nameAr)
    return (
      <span className="context-badge" title={t('context.badgeEntity')}>
        {t('context.activeEntity', { name: name ?? user.activeGovernmentEntityId })}
      </span>
    )
  }

  if (user.supplierOrganizationId) {
    const supplier = supplierMemberships.find(
      (item) => item.supplierId === user.supplierOrganizationId,
    )
    const name =
      i18n.language === 'ar'
        ? (supplier?.legalNameAr ?? supplier?.legalName)
        : (supplier?.legalName ?? supplier?.legalNameAr)
    return (
      <span className="context-badge" title={t('context.badgeSupplier')}>
        {t('context.activeSupplier', { name: name ?? user.supplierOrganizationId })}
      </span>
    )
  }

  if (entityMemberships.length > 0 || supplierMemberships.length > 0) {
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
