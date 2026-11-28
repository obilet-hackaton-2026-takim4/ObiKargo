interface LogoProps {
  /** Light text for dark backgrounds. */
  inverted?: boolean
  className?: string
  /** Show the "Yönetim" caption next to the name. */
  caption?: boolean
}

/** Mark (a parcel in a rounded tile) and the ObiKargo word mark. */
export function Logo({ inverted = false, className = '', caption = false }: LogoProps) {
  return (
    <span className={`inline-flex items-center gap-2.5 ${className}`}>
      <span className="flex size-8 items-center justify-center rounded-[10px] bg-gradient-to-br from-brand-500 to-brand-700 shadow-sm ring-1 ring-white/10">
        <svg viewBox="0 0 32 32" className="size-5" aria-hidden="true">
          <path
            d="M16 7 7 11.5v9L16 25l9-4.5v-9L16 7Zm0 2.2 6.3 3.2L16 15.5l-6.3-3.1L16 9.2Zm-7 4.9 6 3v5.6l-6-3v-5.6Zm8 8.6v-5.6l6-3v5.6l-6 3Z"
            fill="#fff"
          />
        </svg>
      </span>
      <span className="flex items-baseline gap-1.5">
        <span className={`text-[17px] font-bold tracking-tight ${inverted ? 'text-white' : 'text-slate-900'}`}>
          Obi<span className={inverted ? 'text-brand-300' : 'text-brand-700'}>Kargo</span>
        </span>
        {caption && (
          <span className={`text-xs font-medium ${inverted ? 'text-slate-400' : 'text-slate-500'}`}>Yönetim</span>
        )}
      </span>
    </span>
  )
}
