import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react'
import { ApiError } from '../api/httpClient'
import {
  fetchCapabilities,
  fetchEntityMemberships,
  fetchMe,
  fetchSupplierMemberships,
  loginRequest,
  logoutRequest,
} from '../api/authApi'
import { refreshAccessToken, setAccessToken } from '../api/httpClient'
import type {
  CapabilitiesResponse,
  CurrentUserResponse,
  EntityMembershipSummary,
  SupplierMembershipSummary,
} from '../api/types'

export type AuthStatus = 'loading' | 'anonymous' | 'authenticated' | 'signedOut'

type AuthContextValue = {
  status: AuthStatus
  user: CurrentUserResponse | null
  capabilities: CapabilitiesResponse | null
  entityMemberships: EntityMembershipSummary[]
  supplierMemberships: SupplierMembershipSummary[]
  login: (email: string, password: string) => Promise<void>
  logout: () => Promise<void>
  reloadSession: () => Promise<void>
  hasPermission: (permission: string) => boolean
}

const AuthContext = createContext<AuthContextValue | null>(null)

async function loadAuthenticatedState() {
  const [user, capabilities, entityMemberships, supplierMemberships] =
    await Promise.all([
      fetchMe(),
      fetchCapabilities(),
      fetchEntityMemberships(),
      fetchSupplierMemberships(),
    ])
  return { user, capabilities, entityMemberships, supplierMemberships }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('loading')
  const [user, setUser] = useState<CurrentUserResponse | null>(null)
  const [capabilities, setCapabilities] = useState<CapabilitiesResponse | null>(null)
  const [entityMemberships, setEntityMemberships] = useState<EntityMembershipSummary[]>([])
  const [supplierMemberships, setSupplierMemberships] = useState<SupplierMembershipSummary[]>([])

  const applySession = useCallback(
    (payload: Awaited<ReturnType<typeof loadAuthenticatedState>>) => {
      setUser(payload.user)
      setCapabilities(payload.capabilities)
      setEntityMemberships(payload.entityMemberships)
      setSupplierMemberships(payload.supplierMemberships)
      setStatus('authenticated')
    },
    [],
  )

  const clearSession = useCallback((nextStatus: 'anonymous' | 'signedOut' = 'anonymous') => {
    setUser(null)
    setCapabilities(null)
    setEntityMemberships([])
    setSupplierMemberships([])
    setAccessToken(null)
    setStatus(nextStatus)
  }, [])

  const reloadSession = useCallback(async () => {
    const payload = await loadAuthenticatedState()
    applySession(payload)
  }, [applySession])

  useEffect(() => {
    let cancelled = false

    const bootstrap = async () => {
      const refreshed = await refreshAccessToken()
      if (cancelled) {
        return
      }

      if (!refreshed) {
        setStatus('anonymous')
        return
      }

      try {
        const payload = await loadAuthenticatedState()
        if (!cancelled) {
          applySession(payload)
        }
      } catch {
        if (!cancelled) {
          clearSession()
        }
      }
    }

    void bootstrap()

    return () => {
      cancelled = true
    }
  }, [applySession, clearSession])

  const login = useCallback(
    async (email: string, password: string) => {
      await loginRequest(email, password)
      try {
        const payload = await loadAuthenticatedState()
        applySession(payload)
      } catch (error) {
        await logoutRequest()
        if (error instanceof ApiError) {
          throw error
        }
        throw error
      }
    },
    [applySession],
  )

  const logout = useCallback(async () => {
    await logoutRequest()
    clearSession('signedOut')
  }, [clearSession])

  const hasPermission = useCallback(
    (permission: string) => capabilities?.permissions.includes(permission) ?? false,
    [capabilities],
  )

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user,
      capabilities,
      entityMemberships,
      supplierMemberships,
      login,
      logout,
      reloadSession,
      hasPermission,
    }),
    [
      capabilities,
      entityMemberships,
      hasPermission,
      login,
      logout,
      reloadSession,
      status,
      supplierMemberships,
      user,
    ],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext)
  if (!ctx) {
    throw new Error('useAuth must be used within AuthProvider')
  }
  return ctx
}
