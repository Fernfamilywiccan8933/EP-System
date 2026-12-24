import { setAccessToken, setMemoryCsrf, apiFetch } from './httpClient'
import type {
  AccessTokenResponse,
  CapabilitiesResponse,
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
