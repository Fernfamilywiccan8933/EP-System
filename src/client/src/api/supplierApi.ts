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
