import i18n from '../i18n/i18n'
import { CSRF_COOKIE, CSRF_HEADER, readCookie } from './authCookies'
import type { ProblemDetails } from './types'

export class ApiError extends Error {
  readonly status: number
  readonly problem?: ProblemDetails

  constructor(status: number, message: string, problem?: ProblemDetails) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

let accessToken: string | null = null
let memoryCsrf: string | null = null

export function getAccessToken(): string | null {
  return accessToken
}

export function setAccessToken(token: string | null): void {
  accessToken = token
}

export function setMemoryCsrf(token: string | null): void {
  memoryCsrf = token
}

function csrfValue(): string {
  return readCookie(CSRF_COOKIE) ?? memoryCsrf ?? ''
}

function authPathNeedsCsrf(method: string, path: string): boolean {
  if (!path.startsWith('/api/auth')) {
    return false
  }

  if (path === '/api/auth/login') {
    return false
  }

  return method !== 'GET' && method !== 'HEAD'
}

async function parseProblem(response: Response): Promise<ProblemDetails | undefined> {
  const contentType = response.headers.get('content-type') ?? ''
  if (!contentType.includes('json')) {
    return undefined
  }

  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return undefined
  }
}

export type ApiFetchOptions = RequestInit & {
  skipAuth?: boolean
  skipRefreshRetry?: boolean
  responseType?: 'blob'
}

export async function apiFetch<T>(
  path: string,
  options: ApiFetchOptions = {},
): Promise<T> {
  const method = (options.method ?? 'GET').toUpperCase()
  const headers = new Headers(options.headers)

  const locale = i18n.language === 'ar' ? 'ar' : 'en'
  headers.set('Accept-Language', locale)

  if (!headers.has('Content-Type') && options.body) {
    headers.set('Content-Type', 'application/json')
  }

  if (authPathNeedsCsrf(method, path)) {
    headers.set(CSRF_HEADER, csrfValue())
  }

  if (!options.skipAuth && accessToken) {
    headers.set('Authorization', `Bearer ${accessToken}`)
  }

  const response = await fetch(path, {
    ...options,
    method,
    headers,
    credentials: 'include',
  })

  if (
    response.status === 401 &&
    !options.skipAuth &&
    !options.skipRefreshRetry &&
    path !== '/api/auth/refresh'
  ) {
    const refreshed = await refreshAccessToken()
    if (refreshed) {
      return apiFetch<T>(path, { ...options, skipRefreshRetry: true })
    }
  }

  if (response.status === 204) {
    return undefined as T
  }

  if (!response.ok) {
    const problem = await parseProblem(response)
    const message = problem?.title ?? problem?.detail ?? response.statusText
    throw new ApiError(response.status, message, problem)
  }

  if (options.responseType === 'blob') {
    return (await response.blob()) as T
  }

  const contentType = response.headers.get('content-type') ?? ''
  if (contentType.includes('json')) {
    return (await response.json()) as T
  }

  return undefined as T
}

export async function refreshAccessToken(): Promise<boolean> {
  try {
    const session = await apiFetch<{
      accessToken: string
      csrfToken: string
    }>('/api/auth/refresh', {
      method: 'POST',
      skipAuth: true,
      skipRefreshRetry: true,
    })
    setAccessToken(session.accessToken)
    setMemoryCsrf(session.csrfToken)
    return true
  } catch {
    setAccessToken(null)
    setMemoryCsrf(null)
    return false
  }
}
