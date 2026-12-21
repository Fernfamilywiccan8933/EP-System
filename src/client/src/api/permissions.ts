export const Permissions = {
  platformEntitiesCreate: 'platform.entities.create',
  platformEntitiesSuspend: 'platform.entities.suspend',
  platformEntitiesConfigure: 'platform.entities.configure',
  platformCrossEntityGrantManage: 'platform.cross_entity_grant.manage',
  platformUsersInvite: 'platform.users.invite',
  platformAuditRead: 'platform.audit.read',
  entityUsersManage: 'entity.users.manage',
  entityTendersCreate: 'entity.tenders.create',
  entityScoringRunOfficial: 'entity.scoring.run_official',
  entityAwardsDecide: 'entity.awards.decide',
  entityTendersPublish: 'entity.tenders.publish',
  supplierUsersManage: 'supplier.users.manage',
  supplierTendersViewPublished: 'supplier.tenders.view_published',
  supplierBidsSubmit: 'supplier.bids.submit',
  supplierBidsViewOwn: 'supplier.bids.view_own',
} as const

export function canAccessPlatformEntities(permissions: readonly string[]): boolean {
  return (
    permissions.includes(Permissions.platformEntitiesCreate) ||
    permissions.includes(Permissions.platformEntitiesSuspend) ||
    permissions.includes(Permissions.platformEntitiesConfigure)
  )
}

/** Roles assignable through entity membership (excludes supplier/committee-only roles). */
export const SUPPLIER_MEMBERSHIP_ROLES = ['SupplierOrgAdmin', 'SupplierUser'] as const

export const ENTITY_MEMBERSHIP_ROLES = [
  'EntityAdministrator',
  'ProcurementOfficer',
  'TenderCreator',
  'BidOpeningOfficer',
  'FinancialReviewer',
  'ScoringOfficer',
  'AwardApprover',
] as const
