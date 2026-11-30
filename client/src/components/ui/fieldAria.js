// The ids for a field's aria-describedby, so screen readers read the hint and the error after the
// label. Kept in a plain .js file because component files should export only components (Fast Refresh).
export function describedBy(hintId, errorId, hint, error) {
  const ids = [hint && hintId, error && errorId].filter(Boolean)
  return ids.length ? ids.join(' ') : undefined
}
