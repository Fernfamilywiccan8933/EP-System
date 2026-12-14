import { createPath, type Path } from 'react-router-dom'

export function destinationLink(pathname: '/login' | '/context', destination?: Partial<Path>) {
  const search = destination ? new URLSearchParams({ returnTo: createPath(destination) }).toString() : ''
  return { pathname, search }
}

export function returnDestination(search: string): Path | undefined {
  const value = new URLSearchParams(search).get('returnTo')
  if (!value?.startsWith('/') || value.startsWith('//') || value.split(/[?#]/, 1)[0].includes('\\')) return undefined
  const target = new URL(value, window.location.origin)
  if (target.origin !== window.location.origin || /^\/login\/*$/i.test(target.pathname)) return undefined
  return { pathname: target.pathname, search: target.search, hash: target.hash }
}

export function isOrganizationPicker(pathname: string) {
  return /^\/context\/*$/i.test(pathname)
}
