import { canAccessPlatformEntities, Permissions } from '../api/permissions'
import type { CapabilitiesResponse } from '../api/types'

type WorkspaceLink = {
  to: string
  navLabel: string
  homeLabel: string
  scope: 'entity' | 'supplier' | 'platform'
  available: boolean
}

export function workspaceActions(capabilities: CapabilitiesResponse | null) {
  const permissions = capabilities?.permissions ?? []
  const has = (permission: string) => permissions.includes(permission)
  const entity = Boolean(capabilities?.activeGovernmentEntityId)
  const supplier = Boolean(capabilities?.supplierOrganizationId)
  const canCreateTender = entity && has(Permissions.entityTendersCreate)

  const links: WorkspaceLink[] = [
    {
      to: '/entity/tenders',
      navLabel: 'nav.entityTenders',
      homeLabel: 'home.actions.entityTenders',
      scope: 'entity',
      available: entity,
    },
    {
      to: '/supplier/tenders',
      navLabel: 'nav.supplierTenders',
      homeLabel: 'home.actions.supplierTenders',
      scope: 'supplier',
      available: supplier && has(Permissions.supplierTendersViewPublished),
    },
    {
      to: '/supplier/notifications',
      navLabel: 'awards.notifications',
      homeLabel: 'awards.notifications',
      scope: 'supplier',
      available: supplier && has(Permissions.supplierBidsViewOwn),
    },
    {
      to: '/platform/entities',
      navLabel: 'nav.platformEntities',
      homeLabel: 'home.actions.platformEntities',
      scope: 'platform',
      available: canAccessPlatformEntities(permissions),
    },
    {
      to: '/platform/grants',
      navLabel: 'nav.crossEntityGrants',
      homeLabel: 'home.actions.crossEntityGrants',
      scope: 'platform',
      available: has(Permissions.platformCrossEntityGrantManage),
    },
    {
      to: '/entity/memberships',
      navLabel: 'nav.entityMemberships',
      homeLabel: 'home.actions.entityMemberships',
      scope: 'entity',
      available: entity && has(Permissions.entityUsersManage),
    },
    {
      to: '/supplier/memberships',
      navLabel: 'nav.supplierMemberships',
      homeLabel: 'home.actions.supplierMemberships',
      scope: 'supplier',
      available: supplier && has(Permissions.supplierUsersManage),
    },
    {
      to: '/platform/user-enrollment',
      navLabel: 'enrollment.title',
      homeLabel: 'enrollment.title',
      scope: 'platform',
      available: has(Permissions.platformUsersInvite),
    },
    {
      to: '/platform/audit',
      navLabel: 'nav.platformAudit',
      homeLabel: 'home.actions.platformAudit',
      scope: 'platform',
      available: has(Permissions.platformAuditRead),
    },
  ]

  return { canCreateTender, links: links.filter((link) => link.available) }
}
