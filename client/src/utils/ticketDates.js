// Ticket dates the pages show. REOPEN_DAYS must match TicketRules.ReopenDays on the server (US9):
// a Resolved ticket can be re-opened for that many days and then closes automatically.
export const REOPEN_DAYS = 7

// When a Resolved ticket closes automatically (resolvedAt + 7 days), or null for any other status.
// The customer gets this date from the API (permissions.reopenUntil); staff pages compute it here.
export function autoCloseDate(ticket) {
  if (ticket.status !== 'Resolved' || !ticket.resolvedAt) return null
  const date = new Date(ticket.resolvedAt)
  date.setDate(date.getDate() + REOPEN_DAYS)
  return date
}
