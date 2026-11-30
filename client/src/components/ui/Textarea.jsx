import { useId } from 'react'
import { describedBy } from './fieldAria.js'
import { FieldFooter, FieldHint, fieldClasses } from './Input.jsx'

// A labeled multi-line input; same props as Input (label, hint, error, count, register(...) spread).
export default function Textarea({ label, hint, error, id, count, rows = 5, className = '', ...props }) {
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
      <textarea
        id={inputId}
        rows={rows}
        aria-invalid={error ? true : undefined}
        aria-describedby={describedBy(hintId, errorId, hint, error)}
        className={`py-2 ${fieldClasses}`}
        {...props}
      />
      <FieldFooter errorId={errorId} error={error} count={count} max={props.maxLength} />
    </div>
  )
}
