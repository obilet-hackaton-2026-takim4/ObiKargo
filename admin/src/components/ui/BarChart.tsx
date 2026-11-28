import { useState } from 'react'

export interface BarDatum {
  /** Axis label, e.g. "28 Kas". */
  label: string
  value: number
  /** Tooltip title, e.g. "28 Kasım Cumartesi". */
  title?: string
  /** Extra tooltip lines under the value. */
  details?: string[]
}

interface BarChartProps {
  data: BarDatum[]
  /** Formats values on the axis and in the tooltip. */
  format: (value: number) => string
  /** Accessible summary of what the chart shows. */
  label: string
  height?: number
  /** Highlight the last bar (today). */
  highlightLast?: boolean
}

/** "Nice" axis maximum: 1, 2, 2.5 or 5 times a power of ten. */
function niceMax(value: number): number {
  if (value <= 0) return 1
  const power = 10 ** Math.floor(Math.log10(value))
  const step = [1, 2, 2.5, 5, 10].find((s) => s * power >= value) ?? 10
  return step * power
}

/**
 * Single-series column chart in plain HTML, so it reflows with the card. One hue (the brand teal), thin columns
 * rounded at the data end, a recessive three-line grid, and a tooltip per column on hover and focus.
 */
export function BarChart({ data, format, label, height = 200, highlightLast = false }: BarChartProps) {
  const [active, setActive] = useState<number | null>(null)
  const largest = Math.max(0, ...data.map((d) => d.value))
  // At least 4 so the three axis labels stay distinct after rounding to whole units.
  const max = niceMax(Math.max(4, largest))
  const ticks = [max, max / 2, 0]

  return (
    <figure aria-label={label} className="w-full">
      <div className="flex gap-3">
        <div className="tabular flex flex-col justify-between pb-6 text-right text-[11px] text-slate-400" style={{ height }}>
          {ticks.map((tick) => (
            <span key={tick} className="-translate-y-1/2 leading-none first:translate-y-0 last:translate-y-0">
              {format(tick)}
            </span>
          ))}
        </div>
        <div className="relative min-w-0 flex-1">
          <div className="pointer-events-none absolute inset-x-0 top-0 flex flex-col justify-between" style={{ height: height - 24 }}>
            {ticks.map((tick) => (
              <div key={tick} className={`border-t ${tick === 0 ? 'border-slate-300' : 'border-dashed border-slate-200'}`} />
            ))}
          </div>
          {largest === 0 && (
            <p className="absolute inset-x-0 top-1/3 z-10 text-center text-sm text-slate-400">Bu dönemde henüz kayıt yok</p>
          )}
          <div className="relative flex items-end gap-0.5" style={{ height: height - 24 }}>
            {data.map((datum, index) => {
              const percent = (datum.value / max) * 100
              const isActive = active === index
              const isLast = highlightLast && index === data.length - 1
              return (
                <div
                  key={`${datum.label}-${index}`}
                  className="group relative flex h-full flex-1 items-end justify-center"
                  onMouseEnter={() => setActive(index)}
                  onMouseLeave={() => setActive(null)}
                  onFocus={() => setActive(index)}
                  onBlur={() => setActive(null)}
                  tabIndex={0}
                  aria-label={`${datum.title ?? datum.label}: ${format(datum.value)}`}
                >
                  <div
                    className={`w-full max-w-9 rounded-t-[4px] transition-colors ${
                      isActive ? 'bg-brand-800' : isLast ? 'bg-brand-600' : 'bg-brand-400'
                    }`}
                    style={{ height: `${Math.max(datum.value > 0 ? 1.5 : 0, percent)}%` }}
                  />
                  {isActive && (
                    <div className="pointer-events-none absolute bottom-full left-1/2 z-10 mb-2 w-max max-w-56 -translate-x-1/2 rounded-lg bg-ink-900 px-3 py-2 text-xs text-white shadow-lg">
                      <p className="font-medium text-slate-300">{datum.title ?? datum.label}</p>
                      <p className="tabular mt-0.5 text-sm font-semibold">{format(datum.value)}</p>
                      {datum.details?.map((line) => (
                        <p key={line} className="tabular text-slate-300">
                          {line}
                        </p>
                      ))}
                    </div>
                  )}
                </div>
              )
            })}
          </div>
          <div className="mt-2 flex gap-0.5">
            {data.map((datum, index) => (
              <span
                key={`${datum.label}-${index}`}
                className={`flex-1 truncate text-center text-[11px] ${
                  highlightLast && index === data.length - 1 ? 'font-semibold text-slate-700' : 'text-slate-400'
                } ${data.length > 14 && index % 2 === 1 ? 'invisible sm:visible' : ''}`}
              >
                {datum.label}
              </span>
            ))}
          </div>
        </div>
      </div>
    </figure>
  )
}
