# Real-time Hub Contract

**Feature**: [../spec.md](../spec.md) | **Decision**: [../research.md](../research.md) R19, R20

One SignalR hub. Authentication is the same `ts_auth` cookie as the REST API; anonymous connections are
refused (`401`).

- **URL**: `/hubs/notifications` (the Vite dev proxy forwards it with WebSockets enabled).
- **Transport**: WebSockets preferred; SignalR falls back automatically.
- **Reconnect**: the client uses automatic reconnect. After reconnecting it must call `JoinTicket` again
  for the open ticket and re-fetch `GET /notifications/unread-count` and the open ticket.

## Client → server methods

| Method | Arguments | Result | Rules |
|--------|-----------|--------|-------|
| `JoinTicket` | `ticketId: string` | `boolean` | Adds this connection to the ticket's group only if the caller may view the ticket (same rule as `GET /tickets/{id}`); returns `false` otherwise, without revealing whether the ticket exists |
| `LeaveTicket` | `ticketId: string` | — | Removes this connection from the group; harmless if it was never joined |

## Server → client events

### `notificationCreated`

Sent to every connection of the recipient user.

```json
{ "notification": { "id": "...", "ticketId": "...", "ticketTitle": "Cannot log in",
                    "type": "StatusChanged", "message": "Status changed to Resolved",
                    "actorName": "Sara", "isRead": false, "createdAt": "2026-11-28T10:15:00Z" },
  "unreadCount": 4 }
```

Same notification shape as `GET /notifications` items.

### `unreadCountChanged`

Sent to every connection of a user after they mark one or all notifications read (keeps other tabs in sync).

```json
{ "unreadCount": 0 }
```

### `ticketChanged`

Sent to the ticket's group (everyone currently viewing that ticket who passed `JoinTicket`), including
the person who made the change (their page simply reloads again).

```json
{ "ticketId": "...", "kind": "Commented" }
```

`kind` is one of `Commented`, `StatusChanged`, `Reopened`, `Assigned`, `PriorityChanged`. The event carries
no ticket content: the client re-fetches `GET /tickets/{id}`, so every field and permission comes through
the normal REST checks. If that request now answers `404` (e.g. the ticket was reassigned away from the
viewer), the page shows the not-found message.
