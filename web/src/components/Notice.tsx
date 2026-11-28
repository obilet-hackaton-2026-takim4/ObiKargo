import { Info, TriangleAlert } from 'lucide-react'
import type { ReactNode } from 'react'

interface NoticeProps {
  title: string
  children: ReactNode
  /** `warning` for things the user must not miss, `info` for softer hints. */
  tone?: 'warning' | 'info'
}

const tones = {
  warning: { box: 'border-amber-200 bg-amber-50 text-amber-900', icon: TriangleAlert, iconColor: 'text-amber-600' },
  info: { box: 'border-brand-200 bg-brand-50 text-brand-900', icon: Info, iconColor: 'text-brand-600' },
} as const

/** Always-visible information block (not a dismissible toast). */
export default function Notice({ title, children, tone = 'info' }: NoticeProps) {
  const { box, icon: Icon, iconColor } = tones[tone]
  return (
    <aside role="note" className={`flex gap-3 rounded-2xl border p-4 text-sm ${box}`}>
      <Icon className={`mt-0.5 size-5 shrink-0 ${iconColor}`} aria-hidden="true" />
      <div>
        <p className="font-bold">{title}</p>
        <div className="mt-1 leading-relaxed">{children}</div>
      </div>
    </aside>
  )
}
