/** Matches `EProcurement.Api.Auth.AuthCookies`. */
export const REFRESH_COOKIE = 'eprocurement.refresh'
export const CSRF_COOKIE = 'eprocurement.csrf'
export const CSRF_HEADER = 'X-CSRF-Token'

export function readCookie(name: string): string | null {
  if (typeof document === 'undefined') {
    return null
  }

  const prefix = `${name}=`
  const parts = document.cookie.split(';')
  for (const part of parts) {
    const trimmed = part.trim()
    if (trimmed.startsWith(prefix)) {
      return decodeURIComponent(trimmed.slice(prefix.length))
    }
  }

  return null
}
