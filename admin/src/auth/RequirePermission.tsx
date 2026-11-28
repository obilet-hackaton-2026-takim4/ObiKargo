import type { ReactNode } from 'react'
import { ForbiddenPage } from '../pages/ForbiddenPage'
import type { AccessRule } from './permissions'
import { useAuth } from './useAuth'

/**
 * Renders its children only when the current user satisfies the rule;
 * otherwise the 403 page is rendered and the protected screen is never mounted.
 */
export function RequirePermission({ permission, siteAdminOnly, children }: AccessRule & { children: ReactNode }) {
  const { canAccess } = useAuth()
  if (!canAccess({ permission, siteAdminOnly })) return <ForbiddenPage />
  return children
}
