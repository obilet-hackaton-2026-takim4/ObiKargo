import type { ComponentType } from 'react'
import { Permissions, type AccessRule } from '../auth/permissions'
import { BusesPage } from '../pages/BusesPage'
import { CompaniesPage } from '../pages/CompaniesPage'
import { DashboardPage } from '../pages/DashboardPage'
import { ReportsPage } from '../pages/ReportsPage'
import { ShipmentDetailPage } from '../pages/ShipmentDetailPage'
import { ShipmentsPage } from '../pages/ShipmentsPage'
import { TariffsPage } from '../pages/TariffsPage'
import { TicketsPage } from '../pages/TicketsPage'
import { TripsPage } from '../pages/TripsPage'
import { UsersPage } from '../pages/UsersPage'

/** A route without its own sidebar entry (detail/edit pages of a menu item). */
export interface SubRoute {
  /** Absolute path, may contain params (`/kargolar/:orderId`). */
  path: string
  component: ComponentType
}

export interface MenuItem extends AccessRule {
  /** Sidebar label (Turkish). */
  label: string
  /** Absolute path (Turkish slug). */
  path: string
  /** Page rendered at `path`. */
  component: ComponentType
  /** Extra routes of this screen. They inherit `permission` and `siteAdminOnly`. */
  subRoutes?: SubRoute[]
}

/**
 * THE single source of truth for screens.
 *
 * - The sidebar (src/layout/Sidebar.tsx) lists only the items the user can access.
 * - The router (src/navigation/AppRoutes.tsx) creates one guarded route per item
 *   and per sub-route from this same array.
 *
 * So a screen cannot be visible in the menu without being guarded, or guarded
 * differently from what the menu shows. To add a screen, add an entry here.
 */
export const menuItems: MenuItem[] = [
  { label: 'Panel', path: '/', permission: null, component: DashboardPage },
  { label: 'Seferler', path: '/seferler', permission: Permissions.TripsView, component: TripsPage },
  { label: 'Otobüsler', path: '/otobusler', permission: Permissions.BusesManage, component: BusesPage },
  { label: 'Tarifeler', path: '/tarifeler', permission: Permissions.TariffsManage, component: TariffsPage },
  {
    label: 'Kargo Hareketleri',
    path: '/kargolar',
    permission: Permissions.ShipmentsView,
    component: ShipmentsPage,
    subRoutes: [{ path: '/kargolar/:orderId', component: ShipmentDetailPage }],
  },
  { label: 'Raporlar', path: '/raporlar', permission: Permissions.ReportsView, component: ReportsPage },
  {
    label: 'Firmalar',
    path: '/firmalar',
    permission: Permissions.CompaniesManage,
    siteAdminOnly: true,
    component: CompaniesPage,
  },
  { label: 'Kullanıcılar', path: '/kullanicilar', permission: Permissions.UsersManage, component: UsersPage },
  { label: 'Destek Talepleri', path: '/destek-talepleri', permission: Permissions.TicketsView, component: TicketsPage },
]
