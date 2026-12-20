import type { EntityMembershipSummary, SupplierMembershipSummary } from '../api/types'
import { useTranslation } from 'react-i18next'
import { useAuth } from './AuthContext'

export type OrganizationKind = 'entity' | 'supplier'
type Organization = { id: string; kind: OrganizationKind; name: string }
export type OrganizationOption = Organization & { membershipId: string; code: string; status: string }

function organizationName(language: string, english: string, arabic: string | null, fallback: string) {
  return (language.startsWith('ar') ? arabic || english : english || arabic) || fallback
}

export function entityOption(membership: EntityMembershipSummary, language: string): OrganizationOption {
  return {
    id: membership.governmentEntityId,
    kind: 'entity',
    name: organizationName(language, membership.nameEn, membership.nameAr, membership.entityCode),
    membershipId: membership.membershipId,
    code: membership.entityCode,
    status: membership.status,
  }
}

export function supplierOption(membership: SupplierMembershipSummary, language: string): OrganizationOption {
  return {
    id: membership.supplierId,
    kind: 'supplier',
    name: organizationName(language, membership.legalName, membership.legalNameAr, membership.supplierCode),
    membershipId: membership.membershipId,
    code: membership.supplierCode,
    status: membership.status,
  }
}

export function useActiveOrganization(language: string): Organization | null {
  const { t } = useTranslation()
  const { user, entityMemberships, supplierMemberships } = useAuth()
  if (user?.activeGovernmentEntityId) {
    const id = user.activeGovernmentEntityId
    const membership = entityMemberships.find((item) => item.governmentEntityId === id)
    return membership ? entityOption(membership, language) : { id, kind: 'entity', name: t('common.governmentEntity') }
  }

  if (user?.supplierOrganizationId) {
    const id = user.supplierOrganizationId
    const membership = supplierMemberships.find((item) => item.supplierId === id)
    return membership ? supplierOption(membership, language) : { id, kind: 'supplier', name: t('common.supplierOrganization') }
  }

  return null
}
