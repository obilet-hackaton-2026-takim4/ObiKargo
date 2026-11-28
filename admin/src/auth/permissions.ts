import type { Me } from '../api/types'

/**
 * Permission keys issued by the API in `Me.permissions`.
 * Must stay identical to the backend constants.
 */
export const Permissions = {
  TripsView: 'trips.view',
  TripsManage: 'trips.manage',
  BusesManage: 'buses.manage',
  TariffsManage: 'tariffs.manage',
  ShipmentsView: 'shipments.view',
  ShipmentsMeasure: 'shipments.measure',
  ReportsView: 'reports.view',
  CompaniesManage: 'companies.manage',
  UsersManage: 'users.manage',
  TicketsView: 'tickets.view',
  TicketsManage: 'tickets.manage',
} as const

export type PermissionKey = (typeof Permissions)[keyof typeof Permissions]

/** What a screen (menu item / route) requires from the current user. */
export interface AccessRule {
  /** Required permission; null = any authenticated user. */
  permission: PermissionKey | null
  /** Additionally require `Me.isSiteAdmin`. */
  siteAdminOnly?: boolean
}

export function hasPermission(user: Me | null, key: PermissionKey): boolean {
  return user?.permissions.includes(key) ?? false
}

/**
 * Single access decision used by BOTH the sidebar and the route guard.
 * The permission list from the API is the source of truth: site admins get no
 * implicit permissions here.
 */
export function canAccess(user: Me | null, rule: AccessRule): boolean {
  if (!user) return false
  if (rule.siteAdminOnly && !user.isSiteAdmin) return false
  return rule.permission === null || hasPermission(user, rule.permission)
}
