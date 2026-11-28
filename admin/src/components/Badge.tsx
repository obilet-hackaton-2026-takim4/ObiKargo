import type { ReactNode } from 'react'

interface BadgeProps {
  children: ReactNode
  /** Colour classes supplied by the caller, e.g. "bg-amber-50 text-amber-800 ring-amber-200". */
  className: string
}

/** Small rounded label. */
export function Badge({ children, className }: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center rounded-full px-2.5 py-0.5 text-xs font-medium ring-1 ring-inset ${className}`}
    >
      {children}
    </span>
  )
}
