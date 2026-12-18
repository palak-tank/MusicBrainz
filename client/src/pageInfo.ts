/** Results shown on each page of a search. */
export const PAGE_SIZE = 10

export interface PageInfo {
  /** 1-based number of the current page. */
  page: number
  pageCount: number
  /** 1-based position of the first and last result on this page (0 when there are none). */
  from: number
  to: number
  /** Offsets to request for the neighbouring pages, or null at either end. */
  previousOffset: number | null
  nextOffset: number | null
}

export function describePage(total: number, offset: number, limit: number, shown: number): PageInfo {
  const pageCount = Math.max(1, Math.ceil(total / limit))
  const page = Math.floor(offset / limit) + 1
  return {
    page,
    pageCount,
    from: shown > 0 ? offset + 1 : 0,
    to: offset + shown,
    previousOffset: offset > 0 ? Math.max(0, offset - limit) : null,
    nextOffset: offset + limit < total ? offset + limit : null,
  }
}
