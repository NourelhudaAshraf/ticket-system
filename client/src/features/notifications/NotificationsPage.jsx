import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router'
import { listNotifications, markAllRead, markRead } from '../../api/notifications.js'
import Button from '../../components/ui/Button.jsx'
import EmptyState from '../../components/ui/EmptyState.jsx'
import Pagination from '../../components/ui/Pagination.jsx'
import Skeleton from '../../components/ui/Skeleton.jsx'
import { useToast } from '../../components/ui/useToast.js'
import { useApi } from '../../hooks/useApi.js'
import { useRealtime } from '../../realtime/useRealtime.js'
import NotificationItem from './NotificationItem.jsx'

const PAGE_SIZE = 20

// /notifications — every notification of the signed-in user, newest first, 20 per page (FR-133's
// "see older ones"). New ones appear on page 1 without a refresh.
export default function NotificationsPage() {
  const navigate = useNavigate()
  const toast = useToast()
  const { subscribe, reconnectedAt } = useRealtime()
  const [page, setPage] = useState(1)
  const { data, loading, error, reload } = useApi(() => listNotifications({ page, pageSize: PAGE_SIZE }), [page, reconnectedAt])

  useEffect(() => {
    const offCreated = subscribe('notificationCreated', () => page === 1 && reload())
    const offCount = subscribe('unreadCountChanged', () => reload())
    return () => {
      offCreated()
      offCount()
    }
  }, [subscribe, page, reload])

  useEffect(() => {
    if (error) toast.error(error.message)
  }, [error, toast])

  async function open(notification) {
    if (!notification.isRead) await markRead(notification.id).catch(() => {})
    navigate(`/tickets/${notification.ticketId}`)
  }

  async function readAll() {
    try {
      await markAllRead()
      reload()
    } catch (e) {
      toast.error(e.message)
    }
  }

  return (
    <div className="mx-auto max-w-3xl">
      <div className="mb-6 flex flex-col gap-3 md:flex-row md:items-center md:justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-slate-900">Notifications</h1>
          {data && (
            <p className="mt-1 text-sm text-slate-500">
              {data.unreadCount === 0 ? 'No unread notifications' : `${data.unreadCount} unread`}
            </p>
          )}
        </div>
        {data?.unreadCount > 0 && (
          <Button variant="secondary" onClick={readAll}>
            Mark all as read
          </Button>
        )}
      </div>

      {loading && !data ? (
        <div className="space-y-2">
          {[1, 2, 3, 4].map((i) => (
            <Skeleton key={i} className="h-20 w-full" />
          ))}
        </div>
      ) : data?.items.length ? (
        <>
          <ul className="divide-y divide-slate-100 overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm">
            {data.items.map((n) => (
              <li key={n.id}>
                <NotificationItem notification={n} onOpen={open} />
              </li>
            ))}
          </ul>
          <Pagination page={data.page} pageSize={data.pageSize} totalCount={data.totalCount} onPageChange={setPage} />
        </>
      ) : (
        <EmptyState title="You're all caught up" message="Updates on your tickets will appear here." />
      )}
    </div>
  )
}
