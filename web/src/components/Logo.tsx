interface LogoProps {
  /** `light` for dark backgrounds (footer). */
  tone?: 'dark' | 'light'
  className?: string
}

/** Brand mark: a parcel riding on a bus wheel, plus the two-tone wordmark. Decorative; wrap it in a labelled link. */
export default function Logo({ tone = 'dark', className = '' }: LogoProps) {
  return (
    <span className={`inline-flex items-center gap-2 ${className}`} aria-hidden="true">
      <svg viewBox="0 0 32 32" className="size-8 shrink-0" fill="none">
        <rect width="32" height="32" rx="9" className="fill-brand-700" />
        <path d="M8 12.5 16 8l8 4.5v7L16 24l-8-4.5v-7Z" className="fill-white" />
        <path d="m8 12.5 8 4.5 8-4.5M16 17v7" className="stroke-brand-700" strokeWidth="1.6" />
        <path d="m12 10.25 8 4.5" className="stroke-accent-500" strokeWidth="2.2" />
      </svg>
      <span
        className={`text-xl font-extrabold tracking-tight ${tone === 'light' ? 'text-white' : 'text-brand-700'}`}
      >
        Obi<span className={tone === 'light' ? 'text-accent-400' : 'text-accent-600'}>Kargo</span>
      </span>
    </span>
  )
}
