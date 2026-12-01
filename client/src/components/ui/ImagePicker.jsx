import { useEffect, useId, useRef, useState } from 'react'
import { validateImages } from '../../utils/validation.js'

// Chooses up to 5 JPG/PNG images for a post. Controlled like an input: `value` is the array of File
// objects and `onChange` receives the new array. Files that break a rule are never added; their
// messages show under the picker straight away. `error` is a message from the server (e.g. the file
// turned out not to be a real image). The server checks everything again by file content.
export default function ImagePicker({ label = 'Images', value, onChange, error, disabled = false }) {
  const inputRef = useRef(null)
  const hintId = useId()
  const errorId = useId()
  const [rejected, setRejected] = useState([])
  const [dragging, setDragging] = useState(false)

  const messages = [...rejected, ...(error ? [error] : [])]
  const full = value.length >= 5

  function add(files) {
    const { accepted, errors } = validateImages(files, value.length)
    setRejected(errors)
    if (accepted.length > 0) onChange([...value, ...accepted])
  }

  function remove(index) {
    setRejected([])
    onChange(value.filter((_, i) => i !== index))
  }

  function onDrop(event) {
    event.preventDefault()
    setDragging(false)
    if (!disabled) add(event.dataTransfer.files)
  }

  return (
    <div>
      <p className="mb-1.5 block text-sm font-medium text-slate-700">{label}</p>

      {/* Drop zone: on phones it is just the button; from md you can also drag files onto it. */}
      <div
        onDragOver={(event) => {
          event.preventDefault()
          if (!disabled) setDragging(true)
        }}
        onDragLeave={() => setDragging(false)}
        onDrop={onDrop}
        className={`rounded-xl border-2 border-dashed p-3 transition-colors md:p-4 ${
          dragging ? 'border-indigo-400 bg-indigo-50' : 'border-slate-200 bg-slate-50/60'
        }`}
      >
        <div className="flex flex-col items-start gap-2 md:flex-row md:items-center md:gap-4">
          <button
            type="button"
            onClick={() => inputRef.current.click()}
            disabled={disabled || full}
            aria-describedby={hintId}
            className="inline-flex min-h-11 items-center gap-2 rounded-xl bg-white px-4 text-sm font-semibold text-slate-700 shadow-sm ring ring-slate-200 hover:bg-slate-50 disabled:cursor-not-allowed disabled:text-slate-400"
          >
            <span aria-hidden="true">＋</span> Add images
          </button>
          <p id={hintId} className="text-sm text-slate-500">
            JPG or PNG, up to 5 images, 5 MB each<span className="hidden md:inline"> — or drop them here</span>
          </p>
        </div>

        <input
          ref={inputRef}
          type="file"
          accept="image/jpeg,image/png"
          multiple
          hidden
          onChange={(event) => {
            add(event.target.files)
            event.target.value = '' // so choosing the same file again still fires onChange
          }}
        />

        {value.length > 0 && (
          <ul className="mt-3 grid grid-cols-3 gap-2 md:grid-cols-5">
            {value.map((file, index) => (
              <li key={`${file.name}-${file.size}-${file.lastModified}`} className="relative">
                <Preview file={file} />
                <button
                  type="button"
                  onClick={() => remove(index)}
                  disabled={disabled}
                  aria-label={`Remove ${file.name}`}
                  className="absolute top-1 right-1 inline-flex size-11 items-center justify-center rounded-full bg-slate-900/70 text-sm text-white hover:bg-slate-900"
                >
                  ✕
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>

      {messages.length > 0 && (
        <ul id={errorId} role="alert" className="mt-1 space-y-0.5 text-sm text-red-600">
          {messages.map((message) => (
            <li key={message}>{message}</li>
          ))}
        </ul>
      )}
    </div>
  )
}

// A local preview of a chosen file. The object URL points at the file in memory (nothing is
// uploaded yet) and is released when the preview goes away. It is set on the <img> directly, so a
// StrictMode re-run simply makes a fresh URL instead of reusing a released one.
function Preview({ file }) {
  const imgRef = useRef(null)

  useEffect(() => {
    const url = URL.createObjectURL(file)
    imgRef.current.src = url
    return () => URL.revokeObjectURL(url)
  }, [file])

  return <img ref={imgRef} alt={file.name} className="aspect-4/3 w-full rounded-lg bg-slate-200 object-cover" />
}
