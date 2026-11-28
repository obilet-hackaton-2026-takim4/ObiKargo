import type { ReactNode } from 'react'

interface StatusMessageProps {
  variant: 'loading' | 'empty' | 'error'
  title: string
  /** Optional explanation under the title. */
  children?: ReactNode
  /** Optional call to action (retry button, link back, ...). */
  action?: ReactNode
}

const variantClasses: Record<StatusMessageProps['variant'], string> = {
  loading: 'border-slate-200 bg-white text-slate-600',
  empty: 'border-slate-200 bg-white text-slate-700',
  error: 'border-red-200 bg-red-50 text-red-800',
}

/** One consistent block for loading / empty / error states of a page or section. */
export default function StatusMessage({ variant, title, children, action }: StatusMessageProps) {
  return (
    <div
      role={variant === 'error' ? 'alert' : 'status'}
      aria-busy={variant === 'loading'}
      className={`rounded-xl border p-6 text-center ${variantClasses[variant]}`}
    >
      <p className="font-semibold">{title}</p>
      {children ? <div className="mt-1 text-sm">{children}</div> : null}
      {action ? <div className="mt-4 flex justify-center">{action}</div> : null}
    </div>
  )
}
