import type { ReactNode } from 'react'

interface PageHeaderProps {
  title: string
  /** One line under the title. */
  description?: ReactNode
  /** Small text above the title, e.g. a back link or breadcrumb. */
  eyebrow?: ReactNode
  /** Buttons or links shown on the right side of the title. */
  actions?: ReactNode
}

export function PageHeader({ title, description, eyebrow, actions }: PageHeaderProps) {
  return (
    <div className="mb-6 flex flex-wrap items-end justify-between gap-4">
      <div className="min-w-0">
        {eyebrow && <div className="mb-1.5 text-sm text-slate-500">{eyebrow}</div>}
        <h1 className="text-[22px] font-semibold tracking-tight text-slate-900 sm:text-2xl">{title}</h1>
        {description && <p className="mt-1 text-sm text-slate-500">{description}</p>}
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  )
}
