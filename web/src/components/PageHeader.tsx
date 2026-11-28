import type { ReactNode } from 'react'

interface PageHeaderProps {
  title: string
  /** Small label above the title, e.g. the step of a flow. */
  eyebrow?: string
  /** Optional short lead paragraph under the heading. */
  children?: ReactNode
}

/** The single <h1> of a page plus an optional lead text. */
export default function PageHeader({ title, eyebrow, children }: PageHeaderProps) {
  return (
    <div className="mb-6 sm:mb-8">
      {eyebrow ? <p className="eyebrow mb-2">{eyebrow}</p> : null}
      <h1 className="text-2xl font-extrabold text-slate-900 sm:text-3xl">{title}</h1>
      {children ? <div className="mt-2 max-w-2xl text-slate-600">{children}</div> : null}
    </div>
  )
}
