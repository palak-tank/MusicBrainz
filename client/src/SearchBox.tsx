import { useState, type FormEvent, type KeyboardEvent } from 'react'
import type { Artist } from './api/artists'
import { useArtistSuggestions } from './suggestions'

interface SearchBoxProps {
  value: string
  onValueChange: (value: string) => void
  onSearch: (name: string) => void
  searching: boolean
}

const LIST_ID = 'artist-suggestions'

/**
 * Search box with suggestions, following the WAI-ARIA combobox pattern: arrow keys move
 * through suggestions, Enter picks one, Escape closes the list.
 */
export function SearchBox({ value, onValueChange, onSearch, searching }: SearchBoxProps) {
  // Open only while the user is typing; closed after a search, a pick, Escape or blur.
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(-1)
  const suggestions = useArtistSuggestions(value, open)
  const visible = suggestions.length > 0
  const activeIndex = active < suggestions.length ? active : -1

  function close() {
    setOpen(false)
    setActive(-1)
  }

  function choose(artist: Artist) {
    onValueChange(artist.name)
    close()
    onSearch(artist.name)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    close()
    onSearch(value.trim())
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Escape' && open) {
      event.preventDefault()
      close()
      return
    }
    if (!visible) return

    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault()
        setActive((activeIndex + 1) % suggestions.length)
        break
      case 'ArrowUp':
        event.preventDefault()
        setActive(activeIndex <= 0 ? suggestions.length - 1 : activeIndex - 1)
        break
      case 'Enter':
        if (activeIndex >= 0) {
          event.preventDefault()
          choose(suggestions[activeIndex])
        }
        break
    }
  }

  return (
    <form className="search" onSubmit={handleSubmit} role="search">
      <div className="combobox">
        <label htmlFor="artist-name" className="visually-hidden">
          Artist or band name
        </label>
        <input
          id="artist-name"
          type="search"
          role="combobox"
          aria-autocomplete="list"
          aria-expanded={visible}
          aria-controls={LIST_ID}
          aria-activedescendant={activeIndex >= 0 ? `${LIST_ID}-${activeIndex}` : undefined}
          value={value}
          onChange={(e) => {
            onValueChange(e.target.value)
            setOpen(true)
            setActive(-1)
          }}
          onKeyDown={handleKeyDown}
          onBlur={close}
          placeholder="Artist or band name, e.g. Nirvana"
          maxLength={200}
          autoComplete="off"
        />
        <ul id={LIST_ID} role="listbox" aria-label="Suggestions" className="suggestions" hidden={!visible}>
          {suggestions.map((artist, index) => (
            <li
              key={artist.id}
              id={`${LIST_ID}-${index}`}
              role="option"
              aria-selected={index === activeIndex}
              // Keep focus in the input, so blur doesn't close the list before the click.
              onMouseDown={(e) => e.preventDefault()}
              onClick={() => choose(artist)}
            >
              <span className="name">{artist.name}</span>
              {artist.disambiguation && <span className="meta"> ({artist.disambiguation})</span>}
              {artist.country && <span className="meta"> · {artist.country}</span>}
            </li>
          ))}
        </ul>
      </div>
      <button type="submit" disabled={searching || value.trim() === ''}>
        {searching ? 'Searching…' : 'Search'}
      </button>
    </form>
  )
}
