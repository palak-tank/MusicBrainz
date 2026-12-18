import type { PageInfo } from './pageInfo'

interface PaginationProps {
  info: PageInfo
  disabled: boolean
  onPageChange: (offset: number) => void
}

export function Pagination({ info, disabled, onPageChange }: PaginationProps) {
  if (info.pageCount <= 1) return null

  return (
    <nav className="pagination" aria-label="Search result pages">
      <button
        type="button"
        disabled={disabled || info.previousOffset === null}
        onClick={() => info.previousOffset !== null && onPageChange(info.previousOffset)}
      >
        ← Previous
      </button>
      <span>
        Page {info.page.toLocaleString()} of {info.pageCount.toLocaleString()}
      </span>
      <button
        type="button"
        disabled={disabled || info.nextOffset === null}
        onClick={() => info.nextOffset !== null && onPageChange(info.nextOffset)}
      >
        Next →
      </button>
    </nav>
  )
}
