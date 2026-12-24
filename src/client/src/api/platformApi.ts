import { apiFetch } from './httpClient'
import type { GovernmentEntityResponse } from './types'

export function listGovernmentEntities(
  page = 1,
  pageSize = 50,
): Promise<GovernmentEntityResponse[]> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  })
  return apiFetch<GovernmentEntityResponse[]>(`/api/platform/entities?${params}`)
}

export function listGovernmentEntityPage(page: number, search: string, signal: AbortSignal) {
  const params = new URLSearchParams({ page: String(page), pageSize: '50' })
  if (search) params.set('search', search)
  return apiFetch<{ items: GovernmentEntityResponse[]; hasNextPage: boolean }>(`/api/platform/entities/page?${params}`, { signal })
}

export function createGovernmentEntity(body: {
  code: string
  nameEn: string
  nameAr: string
}): Promise<GovernmentEntityResponse> {
  return apiFetch<GovernmentEntityResponse>('/api/platform/entities', {
    method: 'POST',
    body: JSON.stringify(body),
  })
}

export function updateGovernmentEntity(
  id: string,
  body: { nameEn?: string; nameAr?: string; status?: string },
): Promise<GovernmentEntityResponse> {
  return apiFetch<GovernmentEntityResponse>(`/api/platform/entities/${id}`, {
    method: 'PATCH',
    body: JSON.stringify(body),
  })
}
