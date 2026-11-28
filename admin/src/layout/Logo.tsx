interface LogoProps {
  /** Light text for dark backgrounds. */
  inverted?: boolean
  className?: string
  /** Show the "Yönetim" caption next to the name. */
  caption?: boolean
}

/** Same mark and two-tone word mark as the customer site (web/src/components/Logo.tsx). */
export function Logo({ inverted = false, className = '', caption = false }: LogoProps) {
  return (
    <span className={`inline-flex items-center gap-2.5 ${className}`}>
      <svg viewBox="0 0 32 32" className="size-8 shrink-0" fill="none" aria-hidden="true">
        <rect width="32" height="32" rx="9" className={inverted ? 'fill-brand-600' : 'fill-brand-700'} />
        <path d="M8 12.5 16 8l8 4.5v7L16 24l-8-4.5v-7Z" className="fill-white" />
        <path d="m8 12.5 8 4.5 8-4.5M16 17v7" className={inverted ? 'stroke-brand-600' : 'stroke-brand-700'} strokeWidth="1.6" />
        <path d="m12 10.25 8 4.5" className="stroke-accent-500" strokeWidth="2.2" />
      </svg>
      <span className="flex items-baseline gap-1.5">
        <span className={`text-lg font-extrabold tracking-tight ${inverted ? 'text-white' : 'text-brand-900'}`}>
          Obi<span className={inverted ? 'text-accent-400' : 'text-accent-600'}>Kargo</span>
        </span>
        {caption && (
          <span className={`text-xs font-medium ${inverted ? 'text-slate-400' : 'text-slate-500'}`}>Yönetim</span>
        )}
      </span>
    </span>
  )
}
