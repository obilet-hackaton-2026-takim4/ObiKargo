import type { ReactNode } from 'react'

interface SectionCardProps {
  title: string
  /** Optional one-line hint under the title. */
  description?: string
  actions?: ReactNode
  children: ReactNode
}

/** White content card with a header, used by the detail screen. */
export function SectionCard({ title, description, actions, children }: SectionCardProps) {
  return (
    <section className="rounded-lg border border-slate-200 bg-white shadow-sm">
      <div className="flex flex-wrap items-start justify-between gap-2 border-b border-slate-100 px-5 py-4">
        <div>
          <h2 className="text-base font-semibold text-slate-900">{title}</h2>
          {description && <p className="mt-0.5 text-sm text-slate-500">{description}</p>}
        </div>
        {actions}
      </div>
      <div className="px-5 py-4">{children}</div>
    </section>
  )
}
