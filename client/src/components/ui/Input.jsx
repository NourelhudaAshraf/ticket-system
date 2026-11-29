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

// A labeled text input with an optional hint and its error message underneath. Extra props (type,
// placeholder, and the `ref`/`onChange` from react-hook-form's register) go straight to the <input>.
export default function Input({ label, hint, error, id, className = '', ...props }) {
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
      <FieldError id={errorId} message={error} />
    </div>
  )
}
