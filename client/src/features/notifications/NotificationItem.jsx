import { formatRelative } from '../../utils/format.js'

// One notification row, shared by the bell dropdown and the notifications page. Unread ones get a
// tinted background and a dot, so the difference never depends on color alone.
export default function NotificationItem({ notification, onOpen }) {
  const { message, ticketTitle, createdAt, isRead } = notification

  return (
    <button
      type="button"
      onClick={() => onOpen(notification)}
      className={`flex min-h-11 w-full items-start gap-3 px-4 py-3 text-left transition-colors hover:bg-slate-50 focus-visible:bg-slate-50 focus-visible:outline-none ${
        isRead ? 'bg-white' : 'bg-indigo-50/70'
      }`}
    >
      <span
        aria-hidden="true"
        className={`mt-1.5 size-2 shrink-0 rounded-full ${isRead ? 'bg-transparent' : 'bg-indigo-500'}`}
      />
      <span className="min-w-0 flex-1">
        <span className={`block text-sm ${isRead ? 'text-slate-700' : 'font-semibold text-slate-900'}`}>
          {message}
          {!isRead && <span className="sr-only"> (unread)</span>}
        </span>
        <span className="mt-0.5 block truncate text-sm text-slate-500">{ticketTitle}</span>
        <span className="mt-0.5 block text-xs text-slate-400">{formatRelative(createdAt)}</span>
      </span>
    </button>
  )
}
