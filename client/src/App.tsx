import { useRef, useState } from 'react'
import { ApiError, searchArtists, type ArtistSearchResponse } from './api/artists'
import { Pagination } from './Pagination'
import { describePage, PAGE_SIZE } from './pageInfo'
import { SearchBox } from './SearchBox'
import './App.css'

type SearchState =
  | { status: 'idle' }
  // `previous` keeps the current page on screen while the next one loads.
  | { status: 'loading'; previous?: ArtistSearchResponse }
  | { status: 'success'; result: ArtistSearchResponse }
  | { status: 'error'; message: string }

export default function App() {
  const [name, setName] = useState('')
  const [state, setState] = useState<SearchState>({ status: 'idle' })
  const inFlight = useRef<AbortController | null>(null)
  const resultsRef = useRef<HTMLElement>(null)

  async function runSearch(query: string, offset = 0) {
    if (query === '') return

    // Cancel any earlier search so a slow response cannot overwrite a newer one.
    inFlight.current?.abort()
    const controller = new AbortController()
    inFlight.current = controller

    const changingPage = offset > 0 || (state.status === 'success' && state.result.query === query)
    setState({ status: 'loading', previous: changingPage && state.status === 'success' ? state.result : undefined })
    try {
      const result = await searchArtists(query, { offset, limit: PAGE_SIZE }, controller.signal)
      setState({ status: 'success', result })
      // After moving to another page from the bottom of the list, bring its top into view.
      const results = resultsRef.current
      if (changingPage && results && results.getBoundingClientRect().top < 0) {
        results.scrollIntoView({ block: 'start' })
      }
    } catch (error) {
      if (controller.signal.aborted) return
      const message = error instanceof ApiError ? error.message : 'Something went wrong. Please try again.'
      setState({ status: 'error', message })
    }
  }

  const loading = state.status === 'loading'
  const result = state.status === 'success' ? state.result : state.status === 'loading' ? state.previous : undefined
  const page = result && describePage(result.total, result.offset, result.limit, result.artists.length)

  return (
    <main className="page">
      <h1>MusicBrainz artist search</h1>

      <SearchBox value={name} onValueChange={setName} onSearch={runSearch} searching={loading} />

      <section ref={resultsRef} aria-live="polite" aria-busy={loading}>
        {state.status === 'error' && <p className="error">{state.message}</p>}

        {result && result.artists.length === 0 && <p>No artists found for “{result.query}”.</p>}

        {result && page && result.artists.length > 0 && (
          <>
            <p className="summary">
              Showing {page.from.toLocaleString()}–{page.to.toLocaleString()} of {result.total.toLocaleString()}{' '}
              artists for “{result.query}”
            </p>
            <ul className={loading ? 'results loading' : 'results'}>
              {result.artists.map((artist) => (
                <li key={artist.id}>
                  <span className="name">{artist.name}</span>
                  {artist.disambiguation && <span className="meta"> ({artist.disambiguation})</span>}
                  <span className="meta">
                    {[artist.type, artist.country].filter(Boolean).join(' · ')} · score {artist.score}
                  </span>
                </li>
              ))}
            </ul>
            <Pagination
              info={page}
              disabled={loading}
              onPageChange={(offset) => void runSearch(result.query, offset)}
            />
          </>
        )}
      </section>
    </main>
  )
}
