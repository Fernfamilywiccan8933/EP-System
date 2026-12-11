import { apiFetch } from './httpClient'
import type { PlatformAuditLogPageResponse } from './types'

export function listPlatformAuditLogs(
  page = 1,
  pageSize = 50,
  signal?: AbortSignal,
): Promise<PlatformAuditLogPageResponse> {
  const params = new URLSearchParams({
    page: String(page),
    pageSize: String(pageSize),
  })
  return apiFetch<PlatformAuditLogPageResponse>(`/api/platform/audit-logs?${params}`, { signal })
}
