import { useEffect, useMemo, useRef, useState } from 'react'
import { Category } from '../api'

interface Props {
  categories: Category[]
  value: number | null
  onChange: (categoryId: number | null) => void
}

/** Searchable dropdown for picking an existing category: type to filter, arrows + Enter to select. */
export default function CategoryCombobox({ categories, value, onChange }: Props) {
  const selected = categories.find((c) => c.id === value) ?? null
  const [query, setQuery] = useState(selected?.name ?? '')
  const [open, setOpen] = useState(false)
  const [highlightIndex, setHighlightIndex] = useState(0)
  const containerRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    setQuery(selected?.name ?? '')
  }, [selected?.name])

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase()
    if (!q || q === selected?.name.toLowerCase()) return categories
    return categories.filter((c) => c.name.toLowerCase().includes(q))
  }, [categories, query, selected])

  useEffect(() => {
    setHighlightIndex(0)
  }, [query, open])

  useEffect(() => {
    function onOutsideClick(event: MouseEvent) {
      if (!containerRef.current?.contains(event.target as Node)) {
        setOpen(false)
        setQuery(selected?.name ?? '')
      }
    }
    document.addEventListener('mousedown', onOutsideClick)
    return () => document.removeEventListener('mousedown', onOutsideClick)
  }, [selected])

  function select(category: Category) {
    onChange(category.id)
    setQuery(category.name)
    setOpen(false)
  }

  return (
    <div className="combobox" ref={containerRef}>
      <input
        role="combobox"
        aria-expanded={open}
        aria-label="Category"
        placeholder="Type to search categories…"
        value={query}
        onFocus={() => setOpen(true)}
        onChange={(e) => {
          setQuery(e.target.value)
          setOpen(true)
          if (selected && e.target.value !== selected.name) onChange(null)
        }}
        onKeyDown={(e) => {
          if (e.key === 'ArrowDown') {
            e.preventDefault()
            setOpen(true)
            setHighlightIndex((i) => Math.min(i + 1, filtered.length - 1))
          } else if (e.key === 'ArrowUp') {
            e.preventDefault()
            setHighlightIndex((i) => Math.max(i - 1, 0))
          } else if (e.key === 'Enter' && open && filtered[highlightIndex]) {
            e.preventDefault()
            select(filtered[highlightIndex])
          } else if (e.key === 'Escape') {
            setOpen(false)
            setQuery(selected?.name ?? '')
          }
        }}
      />
      {open && (
        <ul className="combobox-list" role="listbox">
          {filtered.length === 0 ? (
            <li className="combobox-empty">No matching categories</li>
          ) : (
            filtered.map((category, index) => (
              <li
                key={category.id}
                role="option"
                aria-selected={category.id === value}
                className={
                  'combobox-option' +
                  (index === highlightIndex ? ' highlighted' : '') +
                  (category.id === value ? ' selected' : '')
                }
                onMouseEnter={() => setHighlightIndex(index)}
                onMouseDown={(e) => {
                  e.preventDefault()
                  select(category)
                }}
              >
                {category.name}
              </li>
            ))
          )}
        </ul>
      )}
    </div>
  )
}
