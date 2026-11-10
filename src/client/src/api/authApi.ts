import { setAccessToken, setMemoryCsrf, apiFetch } from './httpClient'
import type {
  AccessTokenResponse,
  CapabilitiesResponse,
  ContextTokenResult,
  CurrentUserResponse,
  EntityMembershipSummary,
  SupplierMembershipSummary,
} from './types'

export async function loginRequest(
  email: string,
  password: string,
): Promise<AccessTokenResponse> {
  const session = await apiFetch<AccessTokenResponse>('/api/auth/login', {
    method: 'POST',
    skipAuth: true,
    body: JSON.stringify({ email, password }),
  })
  setAccessToken(session.accessToken)
  setMemoryCsrf(session.csrfToken)
  return session
}

export async function logoutRequest(): Promise<void> {
  try {
    await apiFetch<void>('/api/auth/logout', {
      method: 'POST',
      skipAuth: true,
    })
  } finally {
    setAccessToken(null)
    setMemoryCsrf(null)
  }
}

export function fetchMe(): Promise<CurrentUserResponse> {
  return apiFetch<CurrentUserResponse>('/api/auth/me')
}

export function fetchCapabilities(): Promise<CapabilitiesResponse> {
  return apiFetch<CapabilitiesResponse>('/api/me/capabilities')
}

export function fetchEntityMemberships(): Promise<EntityMembershipSummary[]> {
  return apiFetch<EntityMembershipSummary[]>('/api/auth/me/entity-memberships')
}

export function fetchSupplierMemberships(): Promise<SupplierMembershipSummary[]> {
  return apiFetch<SupplierMembershipSummary[]>('/api/auth/me/supplier-memberships')
}

export async function switchEntityContext(
  governmentEntityId: string,
): Promise<ContextTokenResult> {
  const result = await apiFetch<ContextTokenResult>('/api/auth/context/entity', {
    method: 'POST',
    body: JSON.stringify({ governmentEntityId }),
  })
  setAccessToken(result.accessToken)
  return result
}

export async function switchSupplierContext(
  supplierId: string,
): Promise<ContextTokenResult> {
  const result = await apiFetch<ContextTokenResult>('/api/auth/context/supplier', {
    method: 'POST',
    body: JSON.stringify({ supplierId }),
  })
  setAccessToken(result.accessToken)
  return result
}
