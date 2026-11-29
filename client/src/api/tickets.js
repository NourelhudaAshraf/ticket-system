import client from './client.js'

// One function per ticket endpoint; each returns the response body. Errors arrive as the
// { status, code, message, errors } object built in client.js.

// params: { scope, status: [], priority: [], q, sort, dir, page, pageSize }. `indexes: null` sends
// arrays as repeated keys (status=Open&status=Resolved), which is what the API expects.
export const listTickets = (params) =>
  client.get('/tickets', { params, paramsSerializer: { indexes: null } }).then((r) => r.data)

export const getTicket = (id) => client.get(`/tickets/${id}`).then((r) => r.data)

// Builds multipart FormData from text fields plus image files (each appended as "images", which is
// how the API reads a list of files). Like building a form for multer in Express. Content-Type is
// not set by hand: axios adds it with the multipart boundary.
function toFormData(fields, images) {
  const form = new FormData()
  Object.entries(fields).forEach(([name, value]) => form.append(name, value ?? ''))
  images.forEach((file) => form.append('images', file))
  return form
}

// { title, description, categoryId, priority, images } → the new ticket.
export const createTicket = ({ title, description, categoryId, priority, images = [] }) =>
  client.post('/tickets', toFormData({ title, description, categoryId, priority }, images)).then((r) => r.data)

// Text, images, or both → the new comment.
export const addComment = (ticketId, { body, images = [] }) =>
  client.post(`/tickets/${ticketId}/comments`, toFormData({ body }, images)).then((r) => r.data)

// The customer re-opens a Resolved/Closed ticket with a reason (and optional images) → the updated
// ticket. Sent as multipart FormData; axios sets the Content-Type with its boundary on its own.
export const reopenTicket = (ticketId, { reason, images = [] }) =>
  client.post(`/tickets/${ticketId}/reopen`, toFormData({ reason }, images)).then((r) => r.data)

// Agent/admin actions; each returns the updated ticket detail.
export const changeStatus = (ticketId, status) =>
  client.post(`/tickets/${ticketId}/status`, { status }).then((r) => r.data)

export const updatePriority = (ticketId, priority) =>
  client.patch(`/tickets/${ticketId}`, { priority }).then((r) => r.data)

// Moves the ticket to another agent and one of that agent's categories.
export const assignTicket = (ticketId, { agentId, categoryId }) =>
  client.post(`/tickets/${ticketId}/assign`, { agentId, categoryId }).then((r) => r.data)
