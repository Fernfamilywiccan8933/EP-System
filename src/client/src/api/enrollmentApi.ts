import { apiFetch } from './httpClient'

export type EnrollmentKind = 'entity' | 'supplier'
export type EnrollmentOrganization = { id: string; code: string; nameEn: string; nameAr: string | null }
type EnrollmentOptions = { entities: EnrollmentOrganization[]; suppliers: EnrollmentOrganization[] }

export function getEnrollmentOptions(signal: AbortSignal) {
  return apiFetch<EnrollmentOptions>('/api/platform/user-enrollment', { signal })
}

export function createSupplierOrganization(body: { code: string; nameEn: string; nameAr: string }) {
  return apiFetch<EnrollmentOrganization>('/api/platform/user-enrollment/suppliers', { method: 'POST', body: JSON.stringify(body) })
}

export function inviteAccount(body: { email: string; kind: EnrollmentKind; organizationId: string; role?: string; canManageSupplierUsers?: boolean }) {
  return apiFetch<{ token: string }>('/api/platform/user-enrollment/invitations', { method: 'POST', body: JSON.stringify(body) })
}

export function acceptInvitation(token: string, password: string) {
  return apiFetch<void>('/api/auth/signup', { method: 'POST', body: JSON.stringify({ token, password }), skipAuth: true })
}

export function invitationSignupLink(token: string) {
  const url = new URL('/signup', window.location.origin)
  url.hash = new URLSearchParams({ invite: token }).toString()
  return url.toString()
}

export function setSupplierUserManagement(supplierId: string, email: string, enabled: boolean) {
  return apiFetch<void>(`/api/platform/user-enrollment/suppliers/${supplierId}/user-management`, {
    method: 'PUT', body: JSON.stringify({ email, enabled }),
  })
}
