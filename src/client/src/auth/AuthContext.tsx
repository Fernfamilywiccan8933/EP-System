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
  switchEntityContext,
  switchSupplierContext,
} from '../api/authApi'
import { refreshAccessToken, setAccessToken } from '../api/httpClient'
import type {
  CapabilitiesResponse,
  CurrentUserResponse,
  EntityMembershipSummary,
  SupplierMembershipSummary,
} from '../api/types'

export type AuthStatus = 'loading' | 'anonymous' | 'authenticated'

type AuthContextValue = {
  status: AuthStatus
  user: CurrentUserResponse | null
  capabilities: CapabilitiesResponse | null
  entityMemberships: EntityMembershipSummary[]
  supplierMemberships: SupplierMembershipSummary[]
  login: (email: string, password: string) => Promise<{ needsContext: boolean }>
  logout: () => Promise<void>
  reloadSession: () => Promise<void>
  switchEntity: (governmentEntityId: string) => Promise<void>
  switchSupplier: (supplierId: string) => Promise<void>
  hasPermission: (permission: string) => boolean
  needsContextSelection: boolean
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

  const clearSession = useCallback(() => {
    setUser(null)
    setCapabilities(null)
    setEntityMemberships([])
    setSupplierMemberships([])
    setAccessToken(null)
    setStatus('anonymous')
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
        const needsContext =
          (payload.entityMemberships.length > 0 ||
            payload.supplierMemberships.length > 0) &&
          !payload.user.activeGovernmentEntityId &&
          !payload.user.supplierOrganizationId
        return { needsContext }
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
    clearSession()
  }, [clearSession])

  const switchEntity = useCallback(
    async (governmentEntityId: string) => {
      await switchEntityContext(governmentEntityId)
      await reloadSession()
    },
    [reloadSession],
  )

  const switchSupplier = useCallback(
    async (supplierId: string) => {
      await switchSupplierContext(supplierId)
      await reloadSession()
    },
    [reloadSession],
  )

  const hasPermission = useCallback(
    (permission: string) => capabilities?.permissions.includes(permission) ?? false,
    [capabilities],
  )

  const needsContextSelection = useMemo(() => {
    if (status !== 'authenticated' || !user) {
      return false
    }

    const hasMemberships =
      entityMemberships.length > 0 || supplierMemberships.length > 0
    const missingContext =
      !user.activeGovernmentEntityId && !user.supplierOrganizationId

    return hasMemberships && missingContext
  }, [entityMemberships.length, status, supplierMemberships.length, user])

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
      switchEntity,
      switchSupplier,
      hasPermission,
      needsContextSelection,
    }),
    [
      capabilities,
      entityMemberships,
      hasPermission,
      login,
      logout,
      needsContextSelection,
      reloadSession,
      status,
      supplierMemberships,
      switchEntity,
      switchSupplier,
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
