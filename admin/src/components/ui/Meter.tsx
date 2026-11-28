interface MeterProps {
  /** 0-100 */
  percent: number
  label?: string
  /** Turns amber above 75 % and red above 90 % when true. */
  warn?: boolean
}

/** Thin horizontal fill, used for occupancy and capacity. */
export function Meter({ percent, label, warn = true }: MeterProps) {
  const clamped = Math.max(0, Math.min(100, percent))
  const color = !warn || clamped < 75 ? 'bg-brand-600' : clamped < 90 ? 'bg-amber-500' : 'bg-red-500'
  return (
    <div className="flex min-w-24 items-center gap-2">
      <div
        className="h-1.5 flex-1 overflow-hidden rounded-full bg-slate-100"
        role="meter"
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={Math.round(clamped)}
        aria-label={label}
      >
        <div className={`h-full rounded-full ${color}`} style={{ width: `${clamped}%` }} />
      </div>
      <span className="tabular w-9 text-right text-xs font-medium text-slate-600">%{Math.round(clamped)}</span>
    </div>
  )
}
