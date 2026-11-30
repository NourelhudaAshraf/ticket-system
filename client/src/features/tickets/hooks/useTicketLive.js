import { useEffect, useRef } from 'react'
import { useRealtime } from '../../../realtime/useRealtime.js'

// While a ticket page is open, calls onChange() whenever someone changes that ticket — a comment,
// status, priority, re-open or reassignment (FR-135) — and after the live connection comes back
// (FR-137). The event only says "ticket X changed"; onChange should re-fetch the ticket, so every
// field and permission still comes from the normal API checks.
export function useTicketLive(ticketId, onChange) {
  const { subscribe, joinTicket, leaveTicket, reconnectedAt } = useRealtime()

  // Keep the latest callback without re-joining the ticket group every render.
  const onChangeRef = useRef(onChange)
  useEffect(() => {
    onChangeRef.current = onChange
  })

  useEffect(() => {
    if (!ticketId) return undefined
    joinTicket(ticketId)
    const off = subscribe('ticketChanged', (event) => {
      if (event.ticketId === ticketId) onChangeRef.current()
    })
    return () => {
      off()
      leaveTicket(ticketId)
    }
  }, [ticketId, subscribe, joinTicket, leaveTicket])

  // reconnectedAt starts at 0 and only changes after a reconnect.
  useEffect(() => {
    if (reconnectedAt) onChangeRef.current()
  }, [reconnectedAt])
}
