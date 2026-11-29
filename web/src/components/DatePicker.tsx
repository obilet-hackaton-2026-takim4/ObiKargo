import { ChevronLeft, ChevronRight } from 'lucide-react'
import { useEffect, useRef, useState } from 'react'
import { formatDate } from '../lib/format'

interface DatePickerProps {
  id: string
  /** Selected date as YYYY-MM-DD, or '' when nothing is selected. */
  value: string
  onChange: (isoDate: string) => void
  /** Earliest selectable date, YYYY-MM-DD. Earlier days render disabled. */
  min?: string
  disabled?: boolean
  /** Extra classes merged onto `field-box-control`, so callers keep their icon/label spacing. */
  className?: string
}

const WEEKDAY_LABELS = ['Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz']

const monthYearFormatter = new Intl.DateTimeFormat('tr-TR', { month: 'long', year: 'numeric' })

function pad(value: number) {
  return String(value).padStart(2, '0')
}

function toIsoDate(year: number, month: number, day: number) {
  return `${year}-${pad(month + 1)}-${pad(day)}`
}

/** `new Date(year, month, day)` built from a YYYY-MM-DD string, in local time. */
function parseIsoDate(iso: string) {
  const [year, month, day] = iso.split('-').map(Number)
  return new Date(year, month - 1, day)
}

/** Monday-first weekday index (0 = Monday) for the 1st of a month. */
function leadingBlankCount(year: number, month: number) {
  const jsWeekday = new Date(year, month, 1).getDay() // 0 = Sunday
  return (jsWeekday + 6) % 7
}

function daysInMonth(year: number, month: number) {
  return new Date(year, month + 1, 0).getDate()
}

/**
 * Custom calendar date picker (no native `<input type="date">`), so its look matches the rest
 * of the search form instead of the browser/OS picker. Meant to sit inside a `.field-box`
 * wrapper in place of a native date input, so it only renders the trigger button and its
 * calendar popover, not the icon/label markup around it.
 */
export default function DatePicker({ id, value, onChange, min, disabled, className }: DatePickerProps) {
  const [open, setOpen] = useState(false)
  const [viewDate, setViewDate] = useState(() => parseIsoDate(value || min || toIsoDate(1970, 0, 1)))
  const containerRef = useRef<HTMLDivElement>(null)

  // Jump the visible month back to the selection whenever the popover reopens.
  function openPicker() {
    if (disabled) return
    setViewDate(parseIsoDate(value || min || toIsoDate(new Date().getFullYear(), new Date().getMonth(), 1)))
    setOpen(true)
  }

  useEffect(() => {
    if (!open) return
    function handlePointerDown(event: MouseEvent) {
      if (!containerRef.current?.contains(event.target as Node)) setOpen(false)
    }
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') setOpen(false)
    }
    document.addEventListener('mousedown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [open])

  const year = viewDate.getFullYear()
  const month = viewDate.getMonth()
  const blanks = leadingBlankCount(year, month)
  const total = daysInMonth(year, month)
  const cells = [...Array(blanks).fill(null), ...Array.from({ length: total }, (_, index) => index + 1)]

  return (
    <div ref={containerRef} className="contents">
      <button
        id={id}
        type="button"
        aria-haspopup="dialog"
        aria-expanded={open}
        disabled={disabled}
        className={`field-box-control text-left ${className ?? ''}`}
        onClick={() => (open ? setOpen(false) : openPicker())}
      >
        {value ? formatDate(value) : 'Tarih seçin'}
      </button>

      {open ? (
        <div
          role="dialog"
          aria-label="Takvim"
          className="absolute top-full left-0 z-20 mt-1 w-72 rounded-xl border border-slate-200 bg-white p-3 shadow-raised"
        >
          <div className="mb-2 flex items-center justify-between">
            <button
              type="button"
              aria-label="Önceki ay"
              className="icon-btn size-9 text-slate-600 hover:bg-slate-100"
              onClick={() => setViewDate(new Date(year, month - 1, 1))}
            >
              <ChevronLeft className="size-4.5" aria-hidden="true" />
            </button>
            <span className="text-sm font-semibold text-slate-800 capitalize">
              {monthYearFormatter.format(viewDate)}
            </span>
            <button
              type="button"
              aria-label="Sonraki ay"
              className="icon-btn size-9 text-slate-600 hover:bg-slate-100"
              onClick={() => setViewDate(new Date(year, month + 1, 1))}
            >
              <ChevronRight className="size-4.5" aria-hidden="true" />
            </button>
          </div>

          <div className="grid grid-cols-7 gap-1 text-center text-xs font-semibold text-slate-400">
            {WEEKDAY_LABELS.map((label) => (
              <span key={label} className="py-1">
                {label}
              </span>
            ))}
          </div>

          <div className="grid grid-cols-7 gap-1">
            {cells.map((day, index) => {
              if (day === null) return <span key={`blank-${index}`} />
              const iso = toIsoDate(year, month, day)
              const isDisabled = Boolean(min) && iso < min!
              const isSelected = iso === value
              const isToday = iso === toIsoDate(new Date().getFullYear(), new Date().getMonth(), new Date().getDate())
              return (
                <button
                  key={iso}
                  type="button"
                  disabled={isDisabled}
                  aria-current={isToday ? 'date' : undefined}
                  aria-selected={isSelected}
                  onClick={() => {
                    onChange(iso)
                    setOpen(false)
                  }}
                  className={`focus-ring flex size-9 items-center justify-center rounded-lg text-sm font-medium transition-colors duration-100 ${
                    isSelected
                      ? 'bg-brand-700 text-white'
                      : isToday
                        ? 'font-bold text-brand-700 hover:bg-brand-50'
                        : 'text-slate-800 hover:bg-slate-100'
                  } disabled:cursor-not-allowed disabled:text-slate-300 disabled:hover:bg-transparent`}
                >
                  {day}
                </button>
              )
            })}
          </div>
        </div>
      ) : null}
    </div>
  )
}
