import { Link, NavLink } from 'react-router'
import { paths } from '../lib/paths'

const navItems = [
  { to: paths.home, label: 'Sefer Ara', end: true },
  { to: paths.tracking(), label: 'Gönderi Sorgula', end: false },
]

export default function Header() {
  return (
    <header className="sticky top-0 z-30 border-b border-slate-200 bg-white/95 backdrop-blur">
      {/* flex-wrap: on very narrow phones the nav drops below the logo instead of overflowing */}
      <div className="mx-auto flex w-full max-w-5xl flex-wrap items-center justify-between gap-x-4 px-4 py-2 sm:px-6">
        <Link
          to={paths.home}
          className="py-2 text-xl font-bold tracking-tight text-brand-700"
          aria-label="ObiKargo ana sayfa"
        >
          ObiKargo
        </Link>

        <nav aria-label="Ana menü" className="-mx-2 flex items-center">
          {navItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.end}
              className={({ isActive }) =>
                `inline-flex min-h-11 items-center rounded-lg px-2 text-sm font-medium whitespace-nowrap sm:px-3 ${
                  isActive ? 'text-brand-700' : 'text-slate-600 hover:text-slate-900'
                }`
              }
            >
              {item.label}
            </NavLink>
          ))}
        </nav>
      </div>
    </header>
  )
}
