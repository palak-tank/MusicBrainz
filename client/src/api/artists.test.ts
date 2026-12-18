import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, searchArtists, suggestArtists } from './artists'

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('searchArtists', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('calls the search endpoint with the encoded name and page', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse(200, { query: 'AC/DC', artists: [], total: 0, offset: 20, limit: 10 }))
    vi.stubGlobal('fetch', fetchMock)

    const result = await searchArtists('AC/DC', { offset: 20, limit: 10 })

    expect(fetchMock).toHaveBeenCalledWith('/api/v1/artists/search?name=AC%2FDC&limit=10&offset=20', expect.anything())
    expect(result.query).toBe('AC/DC')
  })

  it('calls the suggestions endpoint with the encoded text', async () => {
    const fetchMock = vi.fn().mockResolvedValue(jsonResponse(200, { query: 'AC/D', artists: [] }))
    vi.stubGlobal('fetch', fetchMock)

    await suggestArtists('AC/D')

    expect(fetchMock).toHaveBeenCalledWith('/api/v1/artists/suggestions?name=AC%2FD', expect.anything())
  })

  it('throws the first validation message from a 400 response', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(jsonResponse(400, { errors: { name: ['An artist or band name is required.'] } })),
    )

    await expect(searchArtists('', { offset: 0, limit: 10 })).rejects.toEqual(new ApiError(400, 'An artist or band name is required.'))
  })

  it('throws the problem detail from a 503 response', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(jsonResponse(503, { title: 'Unavailable', detail: 'Please try again shortly.' })),
    )

    await expect(searchArtists('Nirvana', { offset: 0, limit: 10 })).rejects.toMatchObject({ status: 503, message: 'Please try again shortly.' })
  })
})
