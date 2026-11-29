import { createContext, useContext } from 'react'

// Shared by RealtimeProvider.jsx (which provides it) and every component that listens for live
// updates. Kept in its own file so the provider file exports only components (Vite fast refresh),
// the same pattern as auth/useAuth.js.
export const RealtimeContext = createContext(null)

// const { subscribe, joinTicket, leaveTicket, reconnectedAt } = useRealtime()
//   subscribe(event, handler) → unsubscribe function. Events: notificationCreated,
//     unreadCountChanged, ticketChanged (contracts/realtime-hub.md).
//   joinTicket(id) / leaveTicket(id) → start/stop receiving ticketChanged for that ticket.
//   reconnectedAt → changes after the connection comes back; reload anything you show.
export function useRealtime() {
  const realtime = useContext(RealtimeContext)
  if (!realtime) throw new Error('useRealtime must be used inside <RealtimeProvider>')
  return realtime
}
