import { Calculator } from 'lucide-react'
import { useId, useState } from 'react'
import { formatNumber } from '../lib/format'

interface DesiCalculatorProps {
  /** Called with the computed desi (rounded up to one decimal) when the user applies it. */
  onApply: (desi: number) => void
}

const DESI_DIVISOR = 3000

/** Inline helper: package dimensions in cm -> desi (en × boy × yükseklik ÷ 3000). */
export default function DesiCalculator({ onApply }: DesiCalculatorProps) {
  const id = useId()
  const [width, setWidth] = useState('')
  const [length, setLength] = useState('')
  const [height, setHeight] = useState('')

  const values = [width, length, height].map(Number)
  const isComplete = values.every((value) => Number.isFinite(value) && value > 0)
  const desi = isComplete
    ? Math.ceil(((values[0] * values[1] * values[2]) / DESI_DIVISOR) * 10) / 10
    : null

  const fields = [
    { key: 'en', label: 'En', value: width, set: setWidth },
    { key: 'boy', label: 'Boy', value: length, set: setLength },
    { key: 'yukseklik', label: 'Yükseklik', value: height, set: setHeight },
  ]

  return (
    <div className="animate-fade-in rounded-2xl border border-brand-100 bg-brand-50/60 p-4">
      <div className="flex items-start gap-3">
        <span className="flex size-9 shrink-0 items-center justify-center rounded-xl bg-white text-brand-700 shadow-card">
          <Calculator className="size-5" aria-hidden="true" />
        </span>
        <div className="text-sm text-slate-700">
          <p className="font-bold text-slate-900">Desi nedir?</p>
          <p className="mt-0.5">
            Desi, paketin kapladığı hacmi gösterir: en × boy × yükseklik (cm) ÷ 3000. Kutunuzun
            ölçülerini girin, desiyi biz hesaplayalım.
          </p>
        </div>
      </div>

      <div className="mt-4 grid grid-cols-3 gap-2 sm:gap-3">
        {fields.map((field) => (
          <div key={field.key}>
            <label htmlFor={`${id}-${field.key}`} className="mb-1 block text-xs font-semibold text-slate-600">
              {field.label} (cm)
            </label>
            <input
              id={`${id}-${field.key}`}
              type="number"
              inputMode="decimal"
              min={1}
              step="any"
              className="field-input min-h-11"
              value={field.value}
              onChange={(event) => field.set(event.target.value)}
            />
          </div>
        ))}
      </div>

      <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
        <p className="text-sm text-slate-700" aria-live="polite">
          Hesaplanan:{' '}
          <strong className="text-lg text-slate-900">
            {desi === null ? '—' : `${formatNumber(desi)} desi`}
          </strong>
        </p>
        <button
          type="button"
          className="btn btn-primary"
          disabled={desi === null}
          onClick={() => desi !== null && onApply(desi)}
        >
          Desiyi kullan
        </button>
      </div>
    </div>
  )
}
