import { CircleAlert, Inbox, LoaderCircle, type LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'

interface StatusMessageProps {
  variant: 'loading' | 'empty' | 'error'
  title: string
  /** Optional explanation under the title. */
  children?: ReactNode
  /** Optional call to action (retry button, link back, ...). */
  action?: ReactNode
  /** Overrides the default icon of the variant. */
  icon?: LucideIcon
}

const variants: Record<
  StatusMessageProps['variant'],
  { box: string; iconWrap: string; icon: LucideIcon }
> = {
  loading: {
    box: 'border-slate-200 bg-white text-slate-600',
    iconWrap: 'bg-brand-50 text-brand-600',
    icon: LoaderCircle,
  },
  empty: {
    box: 'border-slate-200 bg-white text-slate-600',
    iconWrap: 'bg-slate-100 text-slate-500',
    icon: Inbox,
  },
  error: {
    box: 'border-red-200 bg-red-50/60 text-red-800',
    iconWrap: 'bg-red-100 text-red-600',
    icon: CircleAlert,
  },
}

/** One consistent block for loading / empty / error states of a page or section. */
export default function StatusMessage({
  variant,
  title,
  children,
  action,
  icon,
}: StatusMessageProps) {
  const style = variants[variant]
  const Icon = icon ?? style.icon

  return (
    <div
      role={variant === 'error' ? 'alert' : 'status'}
      aria-busy={variant === 'loading'}
      className={`animate-fade-in flex flex-col items-center rounded-2xl border px-6 py-10 text-center ${style.box}`}
    >
      <span className={`flex size-12 items-center justify-center rounded-full ${style.iconWrap}`}>
        <Icon
          className={`size-6 ${variant === 'loading' ? 'animate-spin' : ''}`}
          aria-hidden="true"
        />
      </span>
      <p className="mt-4 text-base font-bold text-slate-900">{title}</p>
      {children ? <div className="mt-1 max-w-md text-sm">{children}</div> : null}
      {action ? <div className="mt-5 flex flex-wrap justify-center gap-3">{action}</div> : null}
    </div>
  )
}
