import { LogOut, X } from 'lucide-react'
import { NavLink } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { MENU_GROUPS, menuItems } from '../navigation/menu'
import { Logo } from './Logo'
import { initials } from './initials'

interface SidebarProps {
  /** Overlay state below the `lg` breakpoint; always visible from `lg` up. */
  open: boolean
  onClose: () => void
}

export function Sidebar({ open, onClose }: SidebarProps) {
  const { canAccess, user, logout } = useAuth()
  // Items the user may not open are not rendered at all.
  const visibleItems = menuItems.filter((item) => canAccess(item))
  const organization = user?.isSiteAdmin ? 'Site yöneticisi' : (user?.companyName ?? 'Firma atanmamış')

  return (
    <>
      {open && (
        <button
          type="button"
          aria-label="Menüyü kapat"
          onClick={onClose}
          className="fixed inset-0 z-30 bg-ink-950/60 backdrop-blur-[2px] lg:hidden"
        />
      )}
      <aside
        className={`fixed inset-y-0 left-0 z-40 flex w-[264px] shrink-0 flex-col bg-ink-950 text-slate-300 transition-transform duration-200 lg:sticky lg:top-0 lg:h-screen lg:translate-x-0 ${
          open ? 'translate-x-0' : '-translate-x-full'
        }`}
      >
        <div className="flex h-16 items-center justify-between px-5">
          <Logo inverted caption />
          <button type="button" onClick={onClose} aria-label="Menüyü kapat" className="rounded-lg p-1.5 text-slate-400 hover:bg-white/5 lg:hidden">
            <X className="size-5" aria-hidden="true" />
          </button>
        </div>

        <nav aria-label="Ana menü" className="flex-1 space-y-5 overflow-y-auto px-3 pt-2 pb-4">
          {MENU_GROUPS.map((group) => {
            const items = visibleItems.filter((item) => item.group === group)
            if (items.length === 0) return null
            return (
              <div key={group}>
                <p className="px-3 pb-1.5 text-[11px] font-semibold tracking-wider text-slate-500 uppercase">{group}</p>
                <div className="space-y-0.5">
                  {items.map((item) => {
                    const Icon = item.icon
                    return (
                      <NavLink
                        key={item.path}
                        to={item.path}
                        end={item.path === '/'}
                        onClick={onClose}
                        className={({ isActive }) =>
                          `group relative flex items-center gap-3 rounded-lg px-3 py-2 text-sm font-medium transition-colors ${
                            isActive ? 'bg-white/[0.07] text-white' : 'text-slate-400 hover:bg-white/[0.04] hover:text-slate-100'
                          }`
                        }
                      >
                        {({ isActive }) => (
                          <>
                            {isActive && (
                              <span className="absolute inset-y-1.5 left-0 w-[3px] rounded-r-full bg-brand-400" aria-hidden="true" />
                            )}
                            <Icon
                              className={`size-[18px] ${isActive ? 'text-brand-300' : 'text-slate-500 group-hover:text-slate-300'}`}
                              aria-hidden="true"
                            />
                            {item.label}
                          </>
                        )}
                      </NavLink>
                    )
                  })}
                </div>
              </div>
            )
          })}
        </nav>

        {user && (
          <div className="border-t border-white/[0.06] p-3">
            <div className="flex items-center gap-3 rounded-xl px-2 py-2">
              <span className="flex size-9 shrink-0 items-center justify-center rounded-full bg-brand-900 text-xs font-semibold text-brand-100 ring-1 ring-brand-700">
                {initials(user.fullName)}
              </span>
              <div className="min-w-0 flex-1 leading-tight">
                <p className="truncate text-sm font-medium text-white">{user.fullName}</p>
                <p className="truncate text-xs text-slate-500">{organization}</p>
              </div>
              <button
                type="button"
                onClick={logout}
                title="Çıkış yap"
                aria-label="Çıkış yap"
                className="rounded-lg p-2 text-slate-500 transition-colors hover:bg-white/5 hover:text-slate-200"
              >
                <LogOut className="size-4" aria-hidden="true" />
              </button>
            </div>
          </div>
        )}
      </aside>
    </>
  )
}
