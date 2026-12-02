import { useEffect, useId, useRef, useState } from 'react'
import { fieldClasses } from './Input.jsx'

const ALL = '__all'

// A dropdown where several options can be ticked, e.g. statuses. It looks like Select.
//   <MultiSelect label="Status" allLabel="All statuses" options={[{ value, label }]}
//                value={['Open', 'Reopened']} onChange={(next) => ...} />
// `value` is the ticked values; [] means "all" (no filter). The first row, `allLabel`, clears the
// ticks. The list stays open while ticking; it closes on Esc, Tab, or a click outside.
// Keyboard: ↑/↓ move, Space/Enter tick or untick.
export default function MultiSelect({ label, allLabel, options, value, onChange, className = '' }) {
  const buttonId = useId()
  const listId = `${buttonId}-list`
  const buttonRef = useRef(null)
  const listRef = useRef(null)
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)

  const rows = [{ value: ALL, label: allLabel }, ...options]
  const isTicked = (row) => (row.value === ALL ? value.length === 0 : value.includes(row.value))

  // Button text: "All statuses", the names when one or two are ticked, else "3 selected".
  const tickedLabels = options.filter((o) => value.includes(o.value)).map((o) => o.label)
  let summary = allLabel
  if (tickedLabels.length > 2) summary = `${tickedLabels.length} selected`
  else if (tickedLabels.length > 0) summary = tickedLabels.join(', ')

  function toggle(row) {
    if (row.value === ALL) return onChange([])
    const next = value.includes(row.value) ? value.filter((v) => v !== row.value) : [...value, row.value]
    // Keep the options' order, so the URL and the button text don't depend on click order.
    onChange(options.filter((o) => next.includes(o.value)).map((o) => o.value))
  }

  function openList() {
    setActive(0)
    setOpen(true)
  }

  function close() {
    setOpen(false)
    buttonRef.current?.focus()
  }

  // Move focus into the list when it opens, and keep the active row scrolled into view.
  useEffect(() => {
    if (!open) return
    listRef.current?.focus()
    listRef.current?.querySelector(`[data-index="${active}"]`)?.scrollIntoView({ block: 'nearest' })
  }, [open, active])

  function onListKeyDown(event) {
    const keys = {
      ArrowDown: () => setActive((a) => (a + 1) % rows.length),
      ArrowUp: () => setActive((a) => (a - 1 + rows.length) % rows.length),
      Enter: () => toggle(rows[active]),
      ' ': () => toggle(rows[active]),
      Escape: close,
      Tab: () => setOpen(false),
    }
    if (keys[event.key]) {
      if (event.key !== 'Tab') event.preventDefault()
      keys[event.key]()
    }
  }

  return (
    <div className={className}>
      <label htmlFor={buttonId} className="mb-1.5 block text-sm font-medium text-slate-700">
        {label}
      </label>

      <div className="relative">
        <button
          ref={buttonRef}
          id={buttonId}
          type="button"
          aria-haspopup="listbox"
          aria-expanded={open}
          aria-controls={listId}
          onClick={() => (open ? close() : openList())}
          onKeyDown={(event) => {
            if (['ArrowDown', 'ArrowUp', 'Enter', ' '].includes(event.key)) {
              event.preventDefault()
              openList()
            }
          }}
          className={`flex min-h-11 cursor-pointer items-center justify-between gap-2 pr-3 text-left hover:border-slate-300 ${fieldClasses} ${open ? 'border-indigo-500 ring-[0.25rem] ring-indigo-100' : ''}`}
        >
          <span className={`truncate ${value.length === 0 ? 'text-slate-500' : ''}`}>{summary}</span>
          <span className="flex shrink-0 items-center gap-2">
            {value.length > 0 && (
              <span className="rounded-full bg-indigo-100 px-2 py-0.5 text-xs font-semibold text-indigo-700">{value.length}</span>
            )}
            <svg
              viewBox="0 0 20 20"
              fill="currentColor"
              aria-hidden="true"
              className={`size-5 text-slate-400 transition-transform duration-200 ${open ? 'rotate-180 text-indigo-500' : ''}`}
            >
              <path
                fillRule="evenodd"
                d="M5.22 8.22a.75.75 0 0 1 1.06 0L10 11.94l3.72-3.72a.75.75 0 1 1 1.06 1.06l-4.25 4.25a.75.75 0 0 1-1.06 0L5.22 9.28a.75.75 0 0 1 0-1.06Z"
                clipRule="evenodd"
              />
            </svg>
          </span>
        </button>

        {open && (
          <ul
            ref={listRef}
            id={listId}
            role="listbox"
            aria-multiselectable="true"
            tabIndex={-1}
            aria-labelledby={buttonId}
            aria-activedescendant={`${listId}-${active}`}
            onKeyDown={onListKeyDown}
            // Close when focus leaves the list (click outside, Tab away).
            onBlur={(event) => !event.currentTarget.contains(event.relatedTarget) && setOpen(false)}
            className="dropdown-in absolute inset-x-0 top-full z-30 mt-2 max-h-72 overflow-auto rounded-2xl border border-slate-200 bg-white p-1.5 shadow-lg shadow-slate-200/70 focus:outline-none"
          >
            {rows.map((row, index) => {
              const ticked = isTicked(row)
              return (
                <li
                  key={row.value}
                  id={`${listId}-${index}`}
                  data-index={index}
                  role="option"
                  aria-selected={ticked}
                  onMouseEnter={() => setActive(index)}
                  // mousedown (not click) so the list keeps focus and stays open.
                  onMouseDown={(event) => {
                    event.preventDefault()
                    toggle(row)
                  }}
                  className={`flex min-h-11 cursor-pointer items-center gap-3 rounded-xl px-3 text-sm transition-colors ${
                    index === active ? 'bg-indigo-50 text-indigo-900' : 'text-slate-700'
                  } ${row.value === ALL ? 'border-b border-slate-100' : ''}`}
                >
                  <span
                    aria-hidden="true"
                    className={`flex size-5 shrink-0 items-center justify-center rounded-md border ${
                      ticked ? 'border-indigo-600 bg-indigo-600 text-white' : 'border-slate-300 bg-white'
                    }`}
                  >
                    {ticked && (
                      <svg viewBox="0 0 20 20" fill="currentColor" className="size-4">
                        <path
                          fillRule="evenodd"
                          d="M16.704 4.153a.75.75 0 0 1 .143 1.052l-8 10.5a.75.75 0 0 1-1.127.075l-4.5-4.5a.75.75 0 0 1 1.06-1.06l3.894 3.893 7.48-9.817a.75.75 0 0 1 1.05-.143Z"
                          clipRule="evenodd"
                        />
                      </svg>
                    )}
                  </span>
                  <span className={ticked ? 'font-semibold' : ''}>{row.label}</span>
                </li>
              )
            })}
          </ul>
        )}
      </div>
    </div>
  )
}
