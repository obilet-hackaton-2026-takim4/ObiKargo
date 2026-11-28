import { createContext } from 'react'
import type { Me } from '../api/types'
import type { AccessRule, PermissionKey } from './permissions'

/**
 * loading       token present, /me not loaded yet
 * authenticated token present and `user` loaded
 * anonymous     no token
 * error         token present but /me failed for a reason other than 401
 */
export type AuthStatus = 'loading' | 'authenticated' | 'anonymous' | 'error'

export interface AuthContextValue {
  status: AuthStatus
  user: Me | null
  /** Rejects with ApiError on wrong credentials. */
  login: (email: string, password: string) => Promise<Me>
  logout: () => void
  hasPermission: (key: PermissionKey) => boolean
  canAccess: (rule: AccessRule) => boolean
  /** Reload /me after `status === 'error'`. */
  reloadUser: () => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)
