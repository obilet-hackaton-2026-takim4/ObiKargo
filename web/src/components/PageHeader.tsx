import type { ReactNode } from 'react'

interface PageHeaderProps {
  title: string
  /** Optional short lead paragraph under the heading. */
  children?: ReactNode
}

/** The single <h1> of a page plus an optional lead text. */
export default function PageHeader({ title, children }: PageHeaderProps) {
  return (
    <div className="mb-6">
      <h1 className="text-2xl font-bold tracking-tight text-slate-900 sm:text-3xl">{title}</h1>
      {children ? <p className="mt-2 text-slate-600">{children}</p> : null}
    </div>
  )
}
