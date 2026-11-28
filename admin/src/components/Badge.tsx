import type { ReactNode } from 'react'

interface BadgeProps {
  children: ReactNode
  /** Colour classes supplied by the caller, e.g. "bg-amber-50 text-amber-800 ring-amber-200". */
  className: string
  /** Leading dot in the text colour. */
  dot?: boolean
}

/** Small rounded label. */
export function Badge({ children, className, dot = true }: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full px-2 py-0.5 text-xs font-medium whitespace-nowrap ring-1 ring-inset ${className}`}
    >
      {dot && <span className="size-1.5 rounded-full bg-current opacity-70" aria-hidden="true" />}
      {children}
    </span>
  )
}
