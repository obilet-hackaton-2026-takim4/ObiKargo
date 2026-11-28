import { Menu, Search } from 'lucide-react'
import { useState, type FormEvent } from 'react'
import { useNavigate } from 'react-router'
import { useAuth } from '../auth/useAuth'
import { Permissions } from '../auth/permissions'
import { formatTodayLong } from '../lib/format'

interface TopBarProps {
  onMenuClick: () => void
}

export function TopBar({ onMenuClick }: TopBarProps) {
  const { user, hasPermission } = useAuth()
  const navigate = useNavigate()
  const [tracking, setTracking] = useState('')
  if (!user) return null

  const canSearch = hasPermission(Permissions.ShipmentsView)

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const value = tracking.trim()
    if (!value) return
    navigate(`/kargolar?takip=${encodeURIComponent(value)}`)
    setTracking('')
  }

  return (
    <header className="sticky top-0 z-20 flex h-16 items-center gap-3 border-b border-slate-200/70 bg-white/80 px-4 backdrop-blur-md sm:px-6 lg:px-8">
      <button type="button" aria-label="Menüyü aç" onClick={onMenuClick} className="btn btn-ghost -ml-2 px-2 lg:hidden">
        <Menu className="size-5" aria-hidden="true" />
      </button>

      {canSearch && (
        <form onSubmit={search} role="search" className="relative w-full max-w-sm">
          <Search className="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-slate-400" aria-hidden="true" />
          <input
            type="search"
            value={tracking}
            onChange={(event) => setTracking(event.target.value)}
            placeholder="Takip numarasıyla kargo ara…"
            aria-label="Takip numarasıyla kargo ara"
            className="field-input bg-slate-50/80 pl-9"
          />
        </form>
      )}

      <p className="ml-auto hidden text-sm text-slate-500 md:block">{formatTodayLong()}</p>
    </header>
  )
}
