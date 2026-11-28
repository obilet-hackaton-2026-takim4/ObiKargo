/** Palette for company monograms; picked deterministically from the name so a company keeps its color. */
const palette = [
  'bg-brand-100 text-brand-800',
  'bg-accent-100 text-accent-700',
  'bg-emerald-100 text-emerald-800',
  'bg-violet-100 text-violet-800',
  'bg-rose-100 text-rose-800',
  'bg-sky-100 text-sky-800',
  'bg-amber-100 text-amber-800',
  'bg-teal-100 text-teal-800',
]

function hash(value: string): number {
  let result = 0
  for (const char of value) result = (result * 31 + char.charCodeAt(0)) >>> 0
  return result
}

function initials(name: string): string {
  const words = name.split(/\s+/).filter(Boolean)
  return words
    .slice(0, 2)
    .map((word) => word[0])
    .join('')
    .toLocaleUpperCase('tr-TR')
}

/** Monogram badge for a bus company (we have no logos; companies are fictional). Decorative. */
export default function CompanyAvatar({ name, size = 'md' }: { name: string; size?: 'sm' | 'md' }) {
  const sizeClass = size === 'sm' ? 'size-9 text-xs' : 'size-11 text-sm'
  return (
    <span
      aria-hidden="true"
      className={`flex shrink-0 items-center justify-center rounded-xl font-extrabold ${sizeClass} ${palette[hash(name) % palette.length]}`}
    >
      {initials(name)}
    </span>
  )
}
