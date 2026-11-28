import { ShieldCheck } from 'lucide-react'
import type { InsuranceOption } from '../api/types'
import { formatPrice } from '../lib/format'

interface InsurancePickerProps {
  options: InsuranceOption[] | undefined
  isLoading: boolean
  selected: string[]
  onToggle: (code: string) => void
  error?: string | null
}

/**
 * Optional insurance upsell on the payment step. Each cover has a fixed fee that the API adds
 * to the order total; the page only mirrors that sum in the summary. Insurance is optional, so
 * when the list cannot be loaded the section is simply left out.
 */
export default function InsurancePicker({ options, isLoading, selected, onToggle, error }: InsurancePickerProps) {
  if (!isLoading && (!options || options.length === 0)) return null

  return (
    <fieldset className="card min-w-0">
      <legend className="sr-only">Gönderinizi sigortalamak ister misiniz?</legend>
      <h2 className="section-title" aria-hidden="true">
        <span className="flex size-9 items-center justify-center rounded-xl bg-brand-50 text-brand-700">
          <ShieldCheck className="size-5" />
        </span>
        Gönderinizi sigortalamak ister misiniz?
      </h2>
      <p className="mt-1 mb-4 text-sm text-slate-500">
        İsteğe bağlı. Seçtiğiniz güvencenin ücreti toplam tutara eklenir.
      </p>

      <div className="space-y-2">
        {isLoading ? (
          <>
            <div className="skeleton h-18" />
            <div className="skeleton h-18" />
          </>
        ) : (
          options?.map((option) => (
            <label
              key={option.code}
              className="flex min-h-11 cursor-pointer items-start gap-3 rounded-xl border border-slate-200 p-3 text-sm text-slate-700 transition-colors hover:bg-slate-50 has-checked:border-brand-300 has-checked:bg-brand-50/50"
            >
              <input
                type="checkbox"
                className="mt-0.5 size-5 shrink-0"
                checked={selected.includes(option.code)}
                onChange={() => onToggle(option.code)}
              />
              <span className="min-w-0 flex-1">
                <span className="flex flex-wrap items-baseline justify-between gap-x-3">
                  <span className="font-bold text-slate-900">{option.name}</span>
                  <span className="font-bold whitespace-nowrap text-brand-800 tabular-nums">
                    +{formatPrice(option.fee, option.currency)}
                  </span>
                </span>
                <span className="mt-0.5 block text-slate-600">{option.description}</span>
              </span>
            </label>
          ))
        )}
      </div>
      {error ? <p className="field-error">{error}</p> : null}
    </fieldset>
  )
}
