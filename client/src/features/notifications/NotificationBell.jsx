import { useEffect, useRef, useState } from 'react'
import { Link, useNavigate } from 'react-router'
import { getUnreadCount, listNotifications, markAllRead, markRead } from '../../api/notifications.js'
import Spinner from '../../components/ui/Spinner.jsx'
import { useToast } from '../../components/ui/useToast.js'
import { useRealtime } from '../../realtime/useRealtime.js'
import NotificationItem from './NotificationItem.jsx'

const LIST_SIZE = 20

// The bell in the top bar (FR-132–FR-134). The red count updates live from the hub; opening the
// bell loads the 20 newest notifications. On phones the list opens as a full-width sheet under the
// top bar; from sm (40rem) as a dropdown under the bell.
export default function NotificationBell() {
  const navigate = useNavigate()
  const toast = useToast()
  const { subscribe, reconnectedAt } = useRealtime()
  const [count, setCount] = useState(0)
  const [open, setOpen] = useState(false)
  const [items, setItems] = useState(null) // null = not loaded yet
  const [loading, setLoading] = useState(false)
  const wrapperRef = useRef(null)

  // The count on first load, and again after the live connection comes back.
  useEffect(() => {
    let current = true
    getUnreadCount()
      .then((r) => current && setCount(r.unreadCount))
      .catch(() => {})
    return () => {
      current = false
    }
  }, [reconnectedAt])

  // Live events: a new notification, or the count changed in another tab.
  useEffect(() => {
    const offCreated = subscribe('notificationCreated', ({ notification, unreadCount }) => {
      setCount(unreadCount)
      setItems((previous) => (previous ? [notification, ...previous].slice(0, LIST_SIZE) : previous))
    })
    const offCount = subscribe('unreadCountChanged', ({ unreadCount }) => setCount(unreadCount))
    return () => {
      offCreated()
      offCount()
    }
  }, [subscribe])

  // Close on a click outside or on Escape.
  useEffect(() => {
    if (!open) return undefined
    const onPointer = (event) => wrapperRef.current?.contains(event.target) || setOpen(false)
    const onKey = (event) => event.key === 'Escape' && setOpen(false)
    document.addEventListener('pointerdown', onPointer)
    document.addEventListener('keydown', onKey)
    return () => {
      document.removeEventListener('pointerdown', onPointer)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  async function toggle() {
    if (open) {
      setOpen(false)
      return
    }
    setOpen(true)
    setLoading(true)
    try {
      const page = await listNotifications({ pageSize: LIST_SIZE })
      setItems(page.items)
      setCount(page.unreadCount)
    } catch (error) {
      toast.error(error.message)
    } finally {
      setLoading(false)
    }
  }

  function openNotification(notification) {
    setOpen(false)
    if (!notification.isRead) {
      setItems((previous) => previous?.map((n) => (n.id === notification.id ? { ...n, isRead: true } : n)))
      markRead(notification.id)
        .then((r) => setCount(r.unreadCount))
        .catch(() => {})
    }
    navigate(`/tickets/${notification.ticketId}`)
  }

  async function readAll() {
    try {
      const r = await markAllRead()
      setCount(r.unreadCount)
      setItems((previous) => previous?.map((n) => ({ ...n, isRead: true })))
    } catch (error) {
      toast.error(error.message)
    }
  }

  const label = count === 0 ? 'Notifications' : `Notifications, ${count} unread`

  return (
    <div ref={wrapperRef} className="sm:relative">
      <button
        type="button"
        onClick={toggle}
        aria-label={label}
        aria-expanded={open}
        aria-haspopup="true"
        className="relative inline-flex size-11 items-center justify-center rounded-full text-slate-600 transition-colors hover:bg-slate-100 hover:text-slate-900"
      >
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" className="size-6">
          <path d="M18 8a6 6 0 1 0-12 0c0 7-3 9-3 9h18s-3-2-3-9M13.73 21a2 2 0 0 1-3.46 0" />
        </svg>
        {count > 0 && (
          <span
            aria-hidden="true"
            className="absolute top-1 right-1 flex h-5 min-w-5 items-center justify-center rounded-full bg-red-500 px-1 text-xs font-semibold text-white ring-[0.125rem] ring-white"
          >
            {count > 9 ? '9+' : count}
          </span>
        )}
      </button>

      {open && (
        <div className="fixed inset-x-0 top-16 z-40 max-h-[calc(100dvh-4rem)] overflow-hidden border-b border-slate-200 bg-white shadow-xl sm:absolute sm:inset-x-auto sm:top-full sm:right-0 sm:mt-2 sm:max-h-[32rem] sm:w-96 sm:rounded-2xl sm:border">
          <div className="flex items-center justify-between gap-3 border-b border-slate-100 px-4 py-3">
            <h2 className="text-sm font-semibold text-slate-900">Notifications</h2>
            {count > 0 && (
              <button type="button" onClick={readAll} className="min-h-11 text-sm font-medium text-indigo-600 hover:text-indigo-800">
                Mark all as read
              </button>
            )}
          </div>

          <div className="max-h-[calc(100dvh-12rem)] overflow-y-auto sm:max-h-[24rem]">
            {loading && !items ? (
              <div className="flex justify-center py-8">
                <Spinner className="size-6 text-indigo-500" />
              </div>
            ) : items?.length ? (
              <ul className="divide-y divide-slate-100">
                {items.map((n) => (
                  <li key={n.id}>
                    <NotificationItem notification={n} onOpen={openNotification} />
                  </li>
                ))}
              </ul>
            ) : (
              <p className="px-4 py-8 text-center text-sm text-slate-500">You&apos;re all caught up.</p>
            )}
          </div>

          <div className="border-t border-slate-100 px-4 py-2 text-center">
            <Link
              to="/notifications"
              onClick={() => setOpen(false)}
              className="inline-flex min-h-11 items-center text-sm font-medium text-indigo-600 hover:text-indigo-800"
            >
              See all notifications
            </Link>
          </div>
        </div>
      )}
    </div>
  )
}
