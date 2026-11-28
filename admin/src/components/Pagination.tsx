import { ChevronLeft, ChevronRight } from 'lucide-react'

interface PaginationProps {
  page: number
  pageSize: number
  totalCount: number
  onPageChange: (page: number) => void
  /** True while a request is in flight; blocks double clicks. */
  disabled?: boolean
}

export function Pagination({ page, pageSize, totalCount, onPageChange, disabled = false }: PaginationProps) {
  const pageCount = Math.max(1, Math.ceil(totalCount / pageSize))
  const first = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const last = Math.min(totalCount, page * pageSize)

  return (
    <div className="flex flex-wrap items-center justify-between gap-3">
      <p className="tabular text-sm text-slate-500">
        <span className="font-medium text-slate-800">
          {first}–{last}
        </span>{' '}
        / {totalCount} kayıt
      </p>
      <div className="flex items-center gap-2">
        <button
          type="button"
          onClick={() => onPageChange(page - 1)}
          disabled={disabled || page <= 1}
          className="btn btn-secondary btn-sm"
        >
          <ChevronLeft className="size-4" aria-hidden="true" />
          Önceki
        </button>
        <span className="tabular px-1 text-sm text-slate-600">
          {page} / {pageCount}
        </span>
        <button
          type="button"
          onClick={() => onPageChange(page + 1)}
          disabled={disabled || page >= pageCount}
          className="btn btn-secondary btn-sm"
        >
          Sonraki
          <ChevronRight className="size-4" aria-hidden="true" />
        </button>
      </div>
    </div>
  )
}
