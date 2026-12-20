export type AccessTokenResponse = {
  accessToken: string
  expiresAtUtc: string
  csrfToken: string
}

export type CurrentUserResponse = {
  id: string
  email: string
  activeGovernmentEntityId: string | null
  supplierOrganizationId: string | null
}

export type EntityMembershipSummary = {
  membershipId: string
  governmentEntityId: string
  entityCode: string
  nameEn: string
  nameAr: string
  status: string
}

export type SupplierMembershipSummary = {
  membershipId: string
  supplierId: string
  supplierCode: string
  legalName: string
  legalNameAr: string | null
  status: string
}

export type ContextTokenResult = {
  accessToken: string
  expiresAtUtc: string
}

export type CapabilitiesResponse = {
  permissions: string[]
  activeGovernmentEntityId: string | null
  supplierOrganizationId: string | null
}

export type GovernmentEntityResponse = {
  id: string
  code: string
  nameEn: string
  nameAr: string
  status: string
  createdAtUtc: string
  updatedAtUtc: string | null
}

export type CrossEntityGrantResponse = {
  id: string
  sourceGovernmentEntityId: string
  targetGovernmentEntityId: string
  scope: string
  expiresAtUtc: string | null
  createdByUserId: string
  createdAtUtc: string
}

export type EntityMembershipResponse = {
  id: string
  userId: string
  email: string
  status: string
  roles: string[]
  createdAtUtc: string
}

export type SupplierMembershipResponse = EntityMembershipResponse

export type AuditResourceName = { nameEn: string; nameAr?: string | null; code?: string | null }

export type PlatformAuditLogResponse = {
  id: string
  occurredAtUtc: string
  actorUserId: string | null
  action: string
  resourceType: string
  resourceId: string | null
  resource?: { subject: AuditResourceName; target?: AuditResourceName | null; scope?: string | null } | null
  correlationId: string | null
}

export type PlatformAuditLogPageResponse = {
  items: PlatformAuditLogResponse[]
  page: number
  pageSize: number
  totalCount: number
}

export type ProblemDetails = {
  title?: string
  detail?: string
  status?: number
  errors?: Record<string, string[]>
}
