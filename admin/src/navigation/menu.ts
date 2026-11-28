import {
  Building2,
  Bus,
  ChartColumn,
  LayoutDashboard,
  LifeBuoy,
  Package,
  Receipt,
  Route,
  Users,
  type LucideIcon,
} from 'lucide-react'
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
import { TripCreatePage } from '../pages/TripCreatePage'
import { TripDetailPage } from '../pages/TripDetailPage'
import { TripsPage } from '../pages/TripsPage'
import { UsersPage } from '../pages/UsersPage'

/** A route without its own sidebar entry (detail/edit pages of a menu item). */
export interface SubRoute {
  /** Absolute path, may contain params (`/kargolar/:orderId`). */
  path: string
  component: ComponentType
}

/** Sidebar sections, in display order. */
export const MENU_GROUPS = ['Genel', 'Operasyon', 'Filo ve fiyat', 'Analiz', 'Yönetim'] as const
export type MenuGroup = (typeof MENU_GROUPS)[number]

export interface MenuItem extends AccessRule {
  /** Sidebar label (Turkish). */
  label: string
  /** Sidebar section. */
  group: MenuGroup
  icon: LucideIcon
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
  { label: 'Panel', group: 'Genel', icon: LayoutDashboard, path: '/', permission: null, component: DashboardPage },
  {
    label: 'Kargo Hareketleri',
    group: 'Operasyon',
    icon: Package,
    path: '/kargolar',
    permission: Permissions.ShipmentsView,
    component: ShipmentsPage,
    subRoutes: [{ path: '/kargolar/:orderId', component: ShipmentDetailPage }],
  },
  {
    label: 'Seferler',
    group: 'Operasyon',
    icon: Route,
    path: '/seferler',
    permission: Permissions.TripsView,
    component: TripsPage,
    subRoutes: [
      // Listed before the detail route; the form itself also checks trips.manage.
      { path: '/seferler/yeni', component: TripCreatePage },
      { path: '/seferler/:tripId', component: TripDetailPage },
    ],
  },
  { label: 'Otobüsler', group: 'Filo ve fiyat', icon: Bus, path: '/otobusler', permission: Permissions.BusesManage, component: BusesPage },
  { label: 'Tarifeler', group: 'Filo ve fiyat', icon: Receipt, path: '/tarifeler', permission: Permissions.TariffsManage, component: TariffsPage },
  { label: 'Raporlar', group: 'Analiz', icon: ChartColumn, path: '/raporlar', permission: Permissions.ReportsView, component: ReportsPage },
  {
    label: 'Firmalar',
    group: 'Yönetim',
    icon: Building2,
    path: '/firmalar',
    permission: Permissions.CompaniesManage,
    siteAdminOnly: true,
    component: CompaniesPage,
  },
  { label: 'Kullanıcılar', group: 'Yönetim', icon: Users, path: '/kullanicilar', permission: Permissions.UsersManage, component: UsersPage },
  {
    label: 'Destek Talepleri',
    group: 'Yönetim',
    icon: LifeBuoy,
    path: '/destek-talepleri',
    permission: Permissions.TicketsView,
    component: TicketsPage,
  },
]
