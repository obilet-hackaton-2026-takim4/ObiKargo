import { Check } from 'lucide-react'

const steps = ['Sefer seçimi', 'Bilgiler ve ödeme', 'Onay']

/** Progress of the purchase funnel. `current` is the 0-based index of the active step. */
export default function CheckoutSteps({ current }: { current: number }) {
  return (
    <nav aria-label="Sipariş adımları" className="mb-6 sm:mb-8">
      <ol className="flex items-center gap-2 sm:gap-3">
        {steps.map((label, index) => {
          const isDone = index < current
          const isCurrent = index === current
          return (
            <li key={label} className="flex flex-1 items-center gap-2 sm:gap-3 last:flex-none">
              <span
                aria-current={isCurrent ? 'step' : undefined}
                className="flex items-center gap-2"
              >
                <span
                  className={`flex size-7 shrink-0 items-center justify-center rounded-full text-xs font-bold ${
                    isDone
                      ? 'bg-emerald-600 text-white'
                      : isCurrent
                        ? 'bg-brand-700 text-white ring-4 ring-brand-100'
                        : 'bg-slate-200 text-slate-500'
                  }`}
                >
                  {isDone ? <Check className="size-4" aria-hidden="true" /> : index + 1}
                </span>
                <span
                  className={`text-sm font-semibold whitespace-nowrap ${
                    isCurrent ? 'text-slate-900' : 'hidden text-slate-500 sm:inline'
                  }`}
                >
                  {label}
                  {isDone ? <span className="sr-only"> (tamamlandı)</span> : null}
                </span>
              </span>
              {index < steps.length - 1 ? (
                <span
                  aria-hidden="true"
                  className={`h-0.5 min-w-4 flex-1 rounded ${isDone ? 'bg-emerald-600' : 'bg-slate-200'}`}
                />
              ) : null}
            </li>
          )
        })}
      </ol>
    </nav>
  )
}
