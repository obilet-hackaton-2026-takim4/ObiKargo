import { PackageSearch, Search } from 'lucide-react'
import { Link, NavLink } from 'react-router'
import { paths } from '../lib/paths'
import Logo from './Logo'

const navItems = [
  { to: paths.home, label: 'Kargo Gönder', shortLabel: 'Gönder', icon: Search, end: true },
  { to: paths.tracking(), label: 'Gönderi Sorgula', shortLabel: 'Sorgula', icon: PackageSearch, end: false },
]

export default function Header() {
  return (
    <header className="sticky top-0 z-30 border-b pt-[env(safe-area-inset-top)] border-slate-200/80 bg-white/90 backdrop-blur-md">
      <div className="container-page flex h-16 items-center justify-between gap-3">
        <Link to={paths.home} className="focus-ring -ml-1 rounded-lg p-1" aria-label="ObiKargo ana sayfa">
          <Logo />
        </Link>

        <nav aria-label="Ana menü" className="flex items-center gap-1">
          {navItems.map(({ to, label, shortLabel, icon: Icon, end }) => (
            <NavLink
              key={to}
              to={to}
              end={end}
              className={({ isActive }) =>
                `focus-ring inline-flex min-h-11 items-center gap-1.5 rounded-xl px-2 text-sm font-semibold whitespace-nowrap transition-colors sm:px-3.5 ${
                  isActive
                    ? 'bg-brand-50 text-brand-800'
                    : 'text-slate-600 hover:bg-slate-100 hover:text-slate-900'
                }`
              }
            >
              <Icon className="size-4.5" aria-hidden="true" />
              {/* Short label on phones so logo and menu fit on one line at 360px. */}
              <span className="sm:hidden">{shortLabel}</span>
              <span className="hidden sm:inline">{label}</span>
            </NavLink>
          ))}
        </nav>
      </div>
    </header>
  )
}
