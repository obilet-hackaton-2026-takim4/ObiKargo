import type { ReactNode } from 'react'

interface PageHeaderProps {
  title: string
  /** Buttons or links shown on the right side of the title. */
  actions?: ReactNode
}

export function PageHeader({ title, actions }: PageHeaderProps) {
  return (
    <div className="mb-6 flex flex-wrap items-center justify-between gap-3">
      <h1 className="text-2xl font-semibold tracking-tight text-slate-900">{title}</h1>
      {actions}
    </div>
  )
}
