import { TriangleAlert } from 'lucide-react'

interface ErrorNoticeProps {
  /** Turkish, user-facing message (see `getErrorMessage`). */
  message: string
  onRetry?: () => void
}

export function ErrorNotice({ message, onRetry }: ErrorNoticeProps) {
  return (
    <div role="alert" className="flex flex-col items-center gap-3 rounded-2xl border border-red-200 bg-red-50/70 p-6 text-center">
      <TriangleAlert className="size-5 text-red-600" aria-hidden="true" />
      <p className="text-sm font-medium text-red-800">{message}</p>
      {onRetry && (
        <button type="button" onClick={onRetry} className="btn btn-sm btn-danger-outline">
          Tekrar dene
        </button>
      )}
    </div>
  )
}
