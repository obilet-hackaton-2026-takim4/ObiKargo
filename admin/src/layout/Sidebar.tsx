import { NavLink } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { menuItems } from '../navigation/menu'

interface SidebarProps {
  /** Overlay state below the `lg` breakpoint; always visible from `lg` up. */
  open: boolean
  onClose: () => void
}

export function Sidebar({ open, onClose }: SidebarProps) {
  const { canAccess } = useAuth()
  // Items the user may not open are not rendered at all.
  const visibleItems = menuItems.filter((item) => canAccess(item))

  return (
    <>
      {open && (
        <button
          type="button"
          aria-label="Menüyü kapat"
          onClick={onClose}
          className="fixed inset-0 z-30 bg-slate-900/50 lg:hidden"
        />
      )}
      <aside
        className={`fixed inset-y-0 left-0 z-40 flex w-64 shrink-0 flex-col bg-slate-900 text-slate-300 transition-transform lg:static lg:translate-x-0 ${
          open ? 'translate-x-0' : '-translate-x-full'
        }`}
      >
        <div className="flex h-14 items-center px-5 text-lg font-semibold text-white">ObiKargo</div>
        <nav aria-label="Ana menü" className="flex-1 space-y-1 overflow-y-auto px-3 py-3">
          {visibleItems.map((item) => (
            <NavLink
              key={item.path}
              to={item.path}
              end={item.path === '/'}
              onClick={onClose}
              className={({ isActive }) =>
                `block rounded-md px-3 py-2 text-sm font-medium ${
                  isActive ? 'bg-indigo-600 text-white' : 'hover:bg-slate-800 hover:text-white'
                }`
              }
            >
              {item.label}
            </NavLink>
          ))}
        </nav>
      </aside>
    </>
  )
}
