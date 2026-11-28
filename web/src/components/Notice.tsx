import type { ReactNode } from 'react'

interface NoticeProps {
  title: string
  children: ReactNode
  /** `warning` for things the user must not miss, `info` for softer hints. */
  tone?: 'warning' | 'info'
}

const toneClasses: Record<NonNullable<NoticeProps['tone']>, string> = {
  warning: 'border-amber-300 bg-amber-50 text-amber-900',
  info: 'border-brand-200 bg-brand-50 text-brand-900',
}

/** Always-visible information block (not a dismissible toast). */
export default function Notice({ title, children, tone = 'info' }: NoticeProps) {
  return (
    <aside role="note" className={`rounded-xl border p-4 text-sm ${toneClasses[tone]}`}>
      <p className="font-semibold">{title}</p>
      <div className="mt-1">{children}</div>
    </aside>
  )
}
