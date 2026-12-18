// Search-as-you-type suggestions: waits for a pause in typing and at least 3 characters,
// cancels stale requests and remembers recent answers, to keep calls to the API low.
import { useEffect, useState } from 'react'
import { suggestArtists, type Artist, type ArtistSuggestionsResponse } from './api/artists'

export const MIN_SUGGESTION_LENGTH = 3
export const SUGGESTION_DELAY_MS = 400
const MAX_CACHED_QUERIES = 100

type FetchSuggestions = (text: string, signal: AbortSignal) => Promise<ArtistSuggestionsResponse>

export interface SuggestionLoader {
  /** Asks for suggestions for `text`; `onResult` gets them, or [] if there are none or the request failed. */
  request(text: string, onResult: (artists: Artist[]) => void): void
  /** Drops any pending or in-flight request; its result is never delivered. */
  cancel(): void
}

export function createSuggestionLoader(
  fetchSuggestions: FetchSuggestions = suggestArtists,
  delayMs = SUGGESTION_DELAY_MS,
): SuggestionLoader {
  const cache = new Map<string, Artist[]>()
  let timer: ReturnType<typeof setTimeout> | undefined
  let controller: AbortController | undefined

  function cancel() {
    clearTimeout(timer)
    controller?.abort()
    timer = undefined
    controller = undefined
  }

  function request(text: string, onResult: (artists: Artist[]) => void) {
    cancel()

    const query = text.trim().replace(/\s+/g, ' ')
    if (query.length < MIN_SUGGESTION_LENGTH) {
      onResult([])
      return
    }

    const key = query.toLowerCase()
    const cached = cache.get(key)
    if (cached) {
      onResult(cached)
      return
    }

    timer = setTimeout(async () => {
      const current = new AbortController()
      controller = current
      try {
        const { artists } = await fetchSuggestions(query, current.signal)
        if (cache.size >= MAX_CACHED_QUERIES) cache.delete(cache.keys().next().value!)
        cache.set(key, artists)
        if (!current.signal.aborted) onResult(artists)
      } catch {
        // Suggestions are optional: on 429/503 or a network error just show none.
        if (!current.signal.aborted) onResult([])
      }
    }, delayMs)
  }

  return { request, cancel }
}

/** Suggestions for `text` while `enabled` (the user is typing in the box), otherwise none. */
export function useArtistSuggestions(text: string, enabled: boolean): Artist[] {
  const [loader] = useState(createSuggestionLoader)
  const [suggestions, setSuggestions] = useState<Artist[]>([])

  useEffect(() => {
    if (!enabled) return
    loader.request(text, setSuggestions)
    return () => loader.cancel()
  }, [text, enabled, loader])

  return enabled ? suggestions : []
}
