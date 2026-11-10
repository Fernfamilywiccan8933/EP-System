import { apiFetch } from './httpClient'
import type { EntityMembershipResponse } from './types'

export function listEntityMemberships(
  governmentEntityId: string,
  page = 1,
  pageSize = 50,
): Promise<EntityMembershipResponse[]> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  })
  return apiFetch<EntityMembershipResponse[]>(
    `/api/entities/${governmentEntityId}/memberships?${params}`,
  )
}

export function createEntityMembership(
  governmentEntityId: string,
  body: { email: string; roles?: string[] },
): Promise<EntityMembershipResponse> {
  return apiFetch<EntityMembershipResponse>(
    `/api/entities/${governmentEntityId}/memberships`,
    {
      method: 'POST',
      body: JSON.stringify(body),
    },
  )
}

export function revokeEntityMembership(
  governmentEntityId: string,
  membershipId: string,
): Promise<void> {
  return apiFetch<void>(
    `/api/entities/${governmentEntityId}/memberships/${membershipId}`,
    { method: 'DELETE' },
  )
}

export function replaceEntityMembershipRoles(
  governmentEntityId: string,
  membershipId: string,
  roles: string[],
): Promise<EntityMembershipResponse> {
  return apiFetch<EntityMembershipResponse>(
    `/api/entities/${governmentEntityId}/memberships/${membershipId}/roles`,
    {
      method: 'PUT',
      body: JSON.stringify({ roles }),
    },
  )
}
