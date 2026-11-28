import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useCallback, useMemo, useSyncExternalStore, type ReactNode } from 'react'
import { api } from '../api/client'
import type { LoginRequest, LoginResponse, Me } from '../api/types'
import { AuthContext, type AuthContextValue, type AuthStatus } from './AuthContext'
import { canAccess, hasPermission, type AccessRule, type PermissionKey } from './permissions'
import { clearSession, getAccessToken, saveSession, subscribeSession } from './session'

const ME_QUERY_KEY = ['auth', 'me'] as const

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  // Re-renders when the token is saved (login) or cleared (logout, 401).
  const token = useSyncExternalStore(subscribeSession, getAccessToken)

  const meQuery = useQuery({
    queryKey: ME_QUERY_KEY,
    queryFn: ({ signal }) => api.get<Me>('/api/admin/auth/me', { signal }),
    enabled: token !== null,
    staleTime: 5 * 60_000,
  })

  const user = token !== null ? (meQuery.data ?? null) : null

  let status: AuthStatus
  if (token === null) status = 'anonymous'
  else if (user) status = 'authenticated'
  else if (meQuery.isError) status = 'error'
  else status = 'loading'

  const login = useCallback(
    async (email: string, password: string) => {
      const body: LoginRequest = { email, password }
      const result = await api.post<LoginResponse>('/api/admin/auth/login', body, { auth: false })
      // Drop anything cached for a previous user, then seed /me from the response.
      queryClient.clear()
      queryClient.setQueryData(ME_QUERY_KEY, result.user)
      saveSession({ accessToken: result.accessToken, expiresAt: result.expiresAt })
      return result.user
    },
    [queryClient],
  )

  const logout = useCallback(() => {
    clearSession()
    queryClient.clear()
  }, [queryClient])

  const { refetch } = meQuery
  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user,
      login,
      logout,
      hasPermission: (key: PermissionKey) => hasPermission(user, key),
      canAccess: (rule: AccessRule) => canAccess(user, rule),
      reloadUser: () => void refetch(),
    }),
    [status, user, login, logout, refetch],
  )

  return <AuthContext value={value}>{children}</AuthContext>
}
