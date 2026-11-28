import type { ComponentType } from 'react'
import { Route, Routes } from 'react-router'
import type { AccessRule } from '../auth/permissions'
import { RequireAuth } from '../auth/RequireAuth'
import { RequirePermission } from '../auth/RequirePermission'
import { LOGIN_PATH } from '../auth/session'
import { AppLayout } from '../layout/AppLayout'
import { LoginPage } from '../pages/LoginPage'
import { NotFoundPage } from '../pages/NotFoundPage'
import { menuItems } from './menu'

function guardedRoute(path: string, rule: AccessRule, Page: ComponentType) {
  return (
    <Route
      key={path}
      path={path}
      element={
        <RequirePermission permission={rule.permission} siteAdminOnly={rule.siteAdminOnly}>
          <Page />
        </RequirePermission>
      }
    />
  )
}

/** Every panel route is generated from `menuItems`; do not add panel routes by hand. */
export function AppRoutes() {
  return (
    <Routes>
      <Route path={LOGIN_PATH} element={<LoginPage />} />
      <Route
        element={
          <RequireAuth>
            <AppLayout />
          </RequireAuth>
        }
      >
        {menuItems.flatMap((item) => [
          guardedRoute(item.path, item, item.component),
          ...(item.subRoutes ?? []).map((sub) => guardedRoute(sub.path, item, sub.component)),
        ])}
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  )
}
