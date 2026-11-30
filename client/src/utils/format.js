// Small display helpers shared by the ticket pages.

// "4 Nov 2026, 14:05" in the user's own time zone (the API sends UTC).
export const formatDateTime = (value) =>
  value ? new Date(value).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' }) : '—'

const relative = new Intl.RelativeTimeFormat(undefined, { numeric: 'auto' })

// "just now", "5 minutes ago", "yesterday", "3 days ago"; older than a week → a plain date.
export function formatRelative(value) {
  if (!value) return '—'
  const seconds = Math.round((new Date(value).getTime() - Date.now()) / 1000)
  const abs = Math.abs(seconds)

  if (abs < 45) return 'just now'
  if (abs < 3600) return relative.format(Math.round(seconds / 60), 'minute')
  if (abs < 86400) return relative.format(Math.round(seconds / 3600), 'hour')
  if (abs < 7 * 86400) return relative.format(Math.round(seconds / 86400), 'day')
  return new Date(value).toLocaleDateString(undefined, { dateStyle: 'medium' })
}

// "7 Dec 2026, 14:05" — like formatDateTime, used for deadlines (re-open / automatic close).
export const formatDeadline = (value) =>
  value ? new Date(value).toLocaleString(undefined, { day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—'
