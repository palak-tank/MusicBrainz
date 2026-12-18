// Typed client for the MusicBrainz API's artist endpoints.

export interface Artist {
  id: string
  name: string
  disambiguation: string | null
  type: string | null
  country: string | null
  score: number
}

/** One page of search results. */
export interface ArtistSearchResponse {
  query: string
  artists: Artist[]
  /** How many artists matched in total, across all pages. */
  total: number
  offset: number
  limit: number
}

export interface ArtistSuggestionsResponse {
  query: string
  artists: Artist[]
}

export interface PageRequest {
  /** How many results to skip. */
  offset: number
  /** Page size, 1 to 100. */
  limit: number
}

/** An error response from the API, in RFC 7807 Problem Details form. */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

interface ProblemDetails {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

export function searchArtists(
  name: string,
  { offset, limit }: PageRequest,
  signal?: AbortSignal,
): Promise<ArtistSearchResponse> {
  return getJson(`/api/v1/artists/search?name=${encodeURIComponent(name)}&limit=${limit}&offset=${offset}`, signal)
}

/** Up to five artists whose names start with the typed text. Needs at least 3 characters. */
export function suggestArtists(text: string, signal?: AbortSignal): Promise<ArtistSuggestionsResponse> {
  return getJson(`/api/v1/artists/suggestions?name=${encodeURIComponent(text)}`, signal)
}

async function getJson<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { signal, headers: { Accept: 'application/json' } })

  if (!response.ok) {
    throw new ApiError(response.status, await readErrorMessage(response))
  }

  return (await response.json()) as T
}

async function readErrorMessage(response: Response): Promise<string> {
  try {
    const problem = (await response.json()) as ProblemDetails
    const firstValidationError = problem.errors ? Object.values(problem.errors).flat()[0] : undefined
    return firstValidationError ?? problem.detail ?? problem.title ?? `Request failed (${response.status}).`
  } catch {
    return `Request failed (${response.status}).`
  }
}
