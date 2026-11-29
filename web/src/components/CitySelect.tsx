import { useRef, useState, type KeyboardEvent } from 'react'
import type { City } from '../api/types'

interface CitySelectProps {
  id: string
  cities: City[] | undefined
  /** Selected city id as a string (mirrors the raw input value), or '' when nothing is selected. */
  value: string
  onChange: (cityId: string) => void
  placeholder: string
  disabled?: boolean
  /** Extra classes merged onto `field-box-control`, so callers keep their icon/label spacing. */
  className?: string
  /** Called right after a city is picked (click or Enter), so callers can move focus onward. */
  onSelected?: () => void
  /** City id to hide from the list entirely, e.g. the other endpoint's current selection, so the
   *  two fields can never end up with the same city. */
  excludeCityId?: string
  /** City names to pin to the top of the list, in this order, ahead of everything else. */
  priorityNames?: string[]
}

function normalize(text: string) {
  return text.toLocaleLowerCase('tr-TR').trim()
}

/**
 * Searchable replacement for a native `<select>` of cities: a text input that filters the
 * list as you type, with a dropdown of matches. Meant to sit inside a `.field-box` wrapper in
 * place of a `<select class="field-box-control">`, so it only renders the control and its
 * listbox, not the icon/label markup around it.
 *
 * Typing clears the current selection (`onChange('')`) until a city is picked from the list,
 * so the field never reports a city id that does not match the visible text.
 */
export default function CitySelect({
  id,
  cities,
  value,
  onChange,
  placeholder,
  disabled,
  className,
  onSelected,
  excludeCityId,
  priorityNames,
}: CitySelectProps) {
  // `draft` holds what the user is currently typing; while it is `null` the input shows the
  // selected city's name (derived during render, so no effect is needed to keep them in sync
  // across external value changes such as the swap button or an initial value).
  const [draft, setDraft] = useState<string | null>(null)
  const [open, setOpen] = useState(false)
  const [activeIndex, setActiveIndex] = useState(-1)
  const listRef = useRef<HTMLUListElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)

  const selectedName = cities?.find((city) => String(city.id) === value)?.name ?? ''
  const query = draft ?? selectedName

  const available = (cities ?? []).filter((city) => String(city.id) !== excludeCityId)
  const matched =
    query === '' ? available : available.filter((city) => normalize(city.name).includes(normalize(query)))
  // Priority cities bubble to the top, in the given order; the rest keep their original (API)
  // order, relying on the sort being stable.
  const priorityIndex = new Map((priorityNames ?? []).map((name, index) => [name, index]))
  const filtered = [...matched].sort((a, b) => {
    const diff = (priorityIndex.get(a.name) ?? Infinity) - (priorityIndex.get(b.name) ?? Infinity)
    return diff
  })

  function selectCity(city: City) {
    onChange(String(city.id))
    setDraft(null)
    setOpen(false)
    setActiveIndex(-1)
    // Picking a city ends the interaction with this field: drop focus (so it no longer
    // looks editable) and let the caller move focus to the next field in the form.
    inputRef.current?.blur()
    onSelected?.()
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setOpen(true)
      setActiveIndex((index) => Math.min(index + 1, filtered.length - 1))
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActiveIndex((index) => Math.max(index - 1, 0))
    } else if (event.key === 'Enter') {
      if (open && activeIndex >= 0 && filtered[activeIndex]) {
        event.preventDefault()
        selectCity(filtered[activeIndex])
      }
    } else if (event.key === 'Escape') {
      setOpen(false)
      setActiveIndex(-1)
      setDraft(null)
    }
  }

  const listboxId = `${id}-listbox`
  const activeOptionId = activeIndex >= 0 ? `${id}-option-${activeIndex}` : undefined

  return (
    <>
      <input
        ref={inputRef}
        id={id}
        type="text"
        role="combobox"
        aria-expanded={open}
        aria-controls={listboxId}
        aria-autocomplete="list"
        aria-activedescendant={activeOptionId}
        autoComplete="off"
        className={`field-box-control ${className ?? ''}`}
        placeholder={placeholder}
        disabled={disabled}
        value={query}
        onChange={(event) => {
          const text = event.target.value
          setDraft(text)
          setOpen(true)
          setActiveIndex(-1)
          if (value !== '') onChange('')
        }}
        onFocus={() => setOpen(true)}
        onBlur={() => {
          setOpen(false)
          setDraft(null)
        }}
        onKeyDown={handleKeyDown}
      />
      {open && !disabled ? (
        <ul
          ref={listRef}
          id={listboxId}
          role="listbox"
          className="absolute top-full right-0 left-0 z-20 mt-1 flex max-h-72 flex-col gap-0.5 overflow-auto rounded-xl border border-slate-200 bg-white p-1.5 shadow-raised"
        >
          {filtered.length === 0 ? (
            <li className="px-3.5 py-3 text-sm text-slate-500">Sonuç bulunamadı</li>
          ) : (
            filtered.map((city, index) => (
              <li
                key={city.id}
                id={`${id}-option-${index}`}
                role="option"
                aria-selected={String(city.id) === value}
                // onMouseDown (not onClick) fires before the input's onBlur, so the selection
                // still registers even though the dropdown closes on blur.
                onMouseDown={(event) => {
                  event.preventDefault()
                  selectCity(city)
                }}
                className={`flex min-h-11 cursor-pointer items-center rounded-lg px-3.5 py-2.5 text-base font-medium transition-colors duration-100 ${
                  index === activeIndex ? 'bg-brand-50 text-brand-800' : 'text-slate-800 hover:bg-slate-50'
                } ${String(city.id) === value ? 'font-semibold text-brand-700' : ''}`}
              >
                {city.name}
              </li>
            ))
          )}
        </ul>
      ) : null}
    </>
  )
}
