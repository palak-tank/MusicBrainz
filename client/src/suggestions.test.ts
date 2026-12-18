import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { Artist } from './api/artists'
import { createSuggestionLoader, SUGGESTION_DELAY_MS } from './suggestions'

const nirvana: Artist = { id: '1', name: 'Nirvana', disambiguation: null, type: 'Group', country: 'US', score: 100 }

function fakeApi() {
  return vi.fn((text: string, signal: AbortSignal) => {
    void signal
    return Promise.resolve({ query: text, artists: [nirvana] })
  })
}

describe('createSuggestionLoader', () => {
  beforeEach(() => vi.useFakeTimers())
  afterEach(() => vi.useRealTimers())

  it('waits for a pause in typing and only asks for the latest text', async () => {
    const api = fakeApi()
    const onResult = vi.fn()
    const loader = createSuggestionLoader(api)

    loader.request('nir', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS - 1)
    loader.request('nirv', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS)

    expect(api).toHaveBeenCalledTimes(1)
    expect(api).toHaveBeenCalledWith('nirv', expect.any(AbortSignal))
    expect(onResult).toHaveBeenCalledWith([nirvana])
  })

  it('does not call the API for fewer than 3 characters', async () => {
    const api = fakeApi()
    const onResult = vi.fn()
    const loader = createSuggestionLoader(api)

    loader.request('  ni ', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS)

    expect(api).not.toHaveBeenCalled()
    expect(onResult).toHaveBeenCalledWith([])
  })

  it('reuses earlier answers, ignoring case and spacing', async () => {
    const api = fakeApi()
    const onResult = vi.fn()
    const loader = createSuggestionLoader(api)

    loader.request('red hot', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS)
    loader.request('  Red   HOT ', onResult)

    expect(api).toHaveBeenCalledTimes(1)
    expect(onResult).toHaveBeenLastCalledWith([nirvana])
  })

  it('aborts an in-flight request and never delivers its result once cancelled', async () => {
    let resolve!: (value: { query: string; artists: Artist[] }) => void
    let signal!: AbortSignal
    const api = vi.fn((_: string, s: AbortSignal) => {
      signal = s
      return new Promise<{ query: string; artists: Artist[] }>((r) => (resolve = r))
    })
    const onResult = vi.fn()
    const loader = createSuggestionLoader(api)

    loader.request('nirv', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS)
    loader.cancel()
    resolve({ query: 'nirv', artists: [nirvana] })
    await vi.runAllTimersAsync()

    expect(signal.aborted).toBe(true)
    expect(onResult).not.toHaveBeenCalled()
  })

  it('shows no suggestions when the API fails', async () => {
    const api = vi.fn(() => Promise.reject(new Error('503')))
    const onResult = vi.fn()
    const loader = createSuggestionLoader(api)

    loader.request('nirv', onResult)
    await vi.advanceTimersByTimeAsync(SUGGESTION_DELAY_MS)

    expect(onResult).toHaveBeenCalledWith([])
  })
})
