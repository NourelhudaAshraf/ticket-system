import client from './client.js'

// The bell's endpoints (contracts/rest-api.md). Each returns the response body; errors arrive as the
// { status, code, message } object built in client.js. The API only ever returns the caller's own.

// → { items, page, pageSize, totalCount, unreadCount }, newest first.
export const listNotifications = ({ page = 1, pageSize = 20 } = {}) =>
  client.get('/notifications', { params: { page, pageSize } }).then((r) => r.data)

// → { unreadCount }
export const getUnreadCount = () => client.get('/notifications/unread-count').then((r) => r.data)

// Both → { unreadCount } (the new count after marking).
export const markRead = (id) => client.post(`/notifications/${id}/read`).then((r) => r.data)

export const markAllRead = () => client.post('/notifications/read-all').then((r) => r.data)
