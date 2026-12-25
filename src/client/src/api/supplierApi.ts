import { apiFetch } from './httpClient'
import type { SupplierMembershipResponse } from './types'

export function listSupplierMemberships(
  supplierOrganizationId: string,
  page = 1,
  pageSize = 50,
): Promise<SupplierMembershipResponse[]> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  })
  return apiFetch<SupplierMembershipResponse[]>(
    `/api/supplier/organizations/${supplierOrganizationId}/memberships?${params}`,
  )
}

export function createSupplierMembership(
  supplierOrganizationId: string,
  body: { email: string; roles?: string[] },
): Promise<SupplierMembershipResponse> {
  return apiFetch<SupplierMembershipResponse>(
    `/api/supplier/organizations/${supplierOrganizationId}/memberships`,
    {
      method: 'POST',
      body: JSON.stringify(body),
    },
  )
}

export function inviteSupplierRepresentative(supplierId: string, email: string) {
  return apiFetch<{ token: string }>(`/api/supplier/organizations/${supplierId}/invitations`, {
    method: 'POST', body: JSON.stringify({ email }),
  })
}

export function revokeSupplierMembership(supplierId: string, membershipId: string) {
  return apiFetch<void>(`/api/supplier/organizations/${supplierId}/memberships/${membershipId}`, { method: 'DELETE' })
}
