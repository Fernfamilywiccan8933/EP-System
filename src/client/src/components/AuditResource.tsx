import { useTranslation } from 'react-i18next'
import type { AuditResourceName, PlatformAuditLogResponse } from '../api/types'
import { shortReference } from './shortReference'

export function AuditResource({ row }: { row: PlatformAuditLogResponse }) {
  const { t, i18n } = useTranslation()
  const arabic = i18n.language.startsWith('ar')
  const name = (resource: AuditResourceName) => {
    const label = arabic ? resource.nameAr || resource.nameEn : resource.nameEn || resource.nameAr
    return resource.code ? `${label} (${resource.code})` : label
  }
  if (!row.resource) {
    const type = row.resourceType === 'Entity' ? 'GovernmentEntity' : row.resourceType
    const label = t(`platform.audit.types.${type}`, { defaultValue: t('platform.audit.unknownResource') })
    return <span>{label}{row.resourceId && <> · <bdi dir="ltr">{shortReference(row.resourceId)}</bdi></>}</span>
  }

  const { subject, target, scope } = row.resource
  if (!target) return <bdi>{name(subject)}</bdi>

  return <span>
    {t('platform.audit.grantBetween', { source: name(subject), target: name(target) })}
    {scope && <span className="text-muted data-table__secondary">
      {t(`platform.grants.scopes.${scope}`, { defaultValue: scope })}
    </span>}
  </span>
}
