import { useId } from 'react'
import FieldError from './FieldError.jsx'
import { describedBy } from './fieldAria.js'

export const fieldClasses =
  'block w-full rounded-xl border border-slate-200 bg-white px-4 text-base text-slate-900 shadow-sm transition placeholder:text-slate-400 focus:border-indigo-500 focus:outline-none focus:ring-[0.25rem] focus:ring-indigo-100 aria-invalid:border-red-400 aria-invalid:focus:ring-red-100'

// A small grey line under the label that says what to type (e.g. "We'll send a verification link here").
export function FieldHint({ id, hint }) {
  if (!hint) return null
  return (
    <p id={id} className="-mt-1 mb-1.5 text-sm text-slate-500">
      {hint}
    </p>
  )
}

// The line under a field: the error message on the left and, when `count` and `max` are given, a
// "12 / 150" character counter on the right. The counter turns amber near the limit and red at it.
export function FieldFooter({ errorId, error, count, max }) {
  const showCount = typeof count === 'number' && typeof max === 'number'
  if (!showCount) return <FieldError id={errorId} message={error} />

  let tone = 'text-slate-400'
  if (count >= max) tone = 'text-red-600'
  else if (count >= max * 0.9) tone = 'text-amber-600'
  return (
    <div className="flex items-start justify-between gap-3">
      <div className="min-w-0 flex-1">
        <FieldError id={errorId} message={error} />
      </div>
      <span className={`mt-1 shrink-0 text-xs tabular-nums ${tone}`}>
        {count.toLocaleString()} / {max.toLocaleString()}
      </span>
    </div>
  )
}

// A labeled text input with an optional hint and its error message underneath. Extra props (type,
// placeholder, and the `ref`/`onChange` from react-hook-form's register) go straight to the <input>.
// `count` (the current text length) + `maxLength` show a character counter under the field.
export default function Input({ label, hint, error, id, count, className = '', ...props }) {
  const generatedId = useId()
  const inputId = id ?? generatedId
  const errorId = `${inputId}-error`
  const hintId = `${inputId}-hint`

  return (
    <div className={className}>
      <label htmlFor={inputId} className="mb-1.5 block text-sm font-medium text-slate-700">
        {label}
      </label>
      <FieldHint id={hintId} hint={hint} />
      <input
        id={inputId}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(hintId, errorId, hint, error)}
        className={`min-h-11 ${fieldClasses}`}
        {...props}
      />
      <FieldFooter errorId={errorId} error={error} count={count} max={props.maxLength} />
    </div>
  )
}
