import { describe, expect, it } from 'vitest'
import { describePage } from './pageInfo'

describe('describePage', () => {
  it('describes the first of several pages', () => {
    expect(describePage(23, 0, 10, 10)).toEqual({
      page: 1,
      pageCount: 3,
      from: 1,
      to: 10,
      previousOffset: null,
      nextOffset: 10,
    })
  })

  it('describes a middle page', () => {
    expect(describePage(23, 10, 10, 10)).toMatchObject({ page: 2, from: 11, to: 20, previousOffset: 0, nextOffset: 20 })
  })

  it('describes a short last page', () => {
    expect(describePage(23, 20, 10, 3)).toMatchObject({ page: 3, pageCount: 3, from: 21, to: 23, nextOffset: null })
  })

  it('has no next page when the total fills the last page exactly', () => {
    expect(describePage(20, 10, 10, 10).nextOffset).toBeNull()
  })

  it('treats no results as a single empty page', () => {
    expect(describePage(0, 0, 10, 0)).toMatchObject({ page: 1, pageCount: 1, from: 0, to: 0, nextOffset: null })
  })
})
