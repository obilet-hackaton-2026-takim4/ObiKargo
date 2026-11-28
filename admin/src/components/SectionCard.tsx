import type { ReactNode } from 'react'

interface SectionCardProps {
  title: string
  /** Optional one-line hint under the title. */
  description?: string
  actions?: ReactNode
  children: ReactNode
  /** Remove the body padding (tables that run edge to edge). */
  flush?: boolean
}

/** White content card with a header. */
export function SectionCard({ title, description, actions, children, flush = false }: SectionCardProps) {
  return (
    <section className="card overflow-hidden">
      <div className="flex flex-wrap items-start justify-between gap-2 border-b border-slate-100 px-5 py-4">
        <div>
          <h2 className="text-[15px] font-semibold text-slate-900">{title}</h2>
          {description && <p className="mt-0.5 text-sm text-slate-500">{description}</p>}
        </div>
        {actions}
      </div>
      <div className={flush ? '' : 'px-5 py-4'}>{children}</div>
    </section>
  )
}
