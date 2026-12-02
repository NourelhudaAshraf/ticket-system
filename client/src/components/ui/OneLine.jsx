// One line of text cut with "…" when it is longer than `width` (a max-width class); the full text
// shows on hover (title attribute). Keeps a table row one line tall however long the text is.
export default function OneLine({ text, width, className = '' }) {
  return (
    <span title={text} className={`block truncate ${width} ${className}`}>
      {text}
    </span>
  )
}
