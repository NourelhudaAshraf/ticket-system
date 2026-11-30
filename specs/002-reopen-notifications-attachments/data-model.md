# Data Model: Re-open Status, Image Attachments, Status Emails & Live Notifications

**Feature**: [spec.md](spec.md) | **Research**: [research.md](research.md)

Changes on top of `specs/001-support-ticket-system/data-model.md`. MongoDB, camelCase field names,
enums stored as text (existing conventions in `Data/MongoDbContext.cs`).

## Enum changes

### `TicketStatus` (`Models/Enums/TicketStatus.cs`)

`Open`, `InProgress`, `Resolved`, `Closed`, **`Reopened`** (new; display label "Re-opened").

### `NotificationType` (new, `Models/Enums/NotificationType.cs`)

`Commented`, `StatusChanged`, `Reopened`, `Assigned`.

## Embedded value: `Attachment` (new, `Models/Entities/Attachment.cs`)

Stored **inside** the ticket (description images) or the comment (comment images); never queried on its
own, so it has no collection.

| Field | Type | Rules |
|-------|------|-------|
| `publicId` | string | Cloudinary public id, e.g. `tickets/{ticketId}/{random}`; used to build signed URLs and to delete |
| `fileName` | string | original name, trimmed, max 255 chars; display only (HTML-encoded by React) |
| `contentType` | string | `image/jpeg` or `image/png`, decided from the file's bytes, not its name |
| `sizeBytes` | long | 1 … 5,242,880 |
| `width`, `height` | int | from Cloudinary's upload result (lets the UI reserve space for thumbnails) |
| `uploadedById` | ObjectId | the user who attached it |
| `uploadedAt` | DateTime (UTC) | |

The URL is **not** stored: a signed URL is generated per response for users who may view the ticket
(research R21).

## Changed collection: `tickets` (`Models/Entities/Ticket.cs`)

| Change | Field | Notes |
|--------|-------|-------|
| added | `attachments: Attachment[]` | 0–5 description images; default `[]` |
| added | `reopenedAt: DateTime?` | last time it entered Re-opened (shown in the Details panel) |
| removed | `relatedTicketId` | property deleted from the class; old documents still load (`IgnoreExtraElements`), value ignored |

`status` may now be `"Reopened"`. Existing indexes already include `status`, so no index changes.

## Changed collection: `ticketComments` (`Models/Entities/Comment.cs`)

| Change | Field | Notes |
|--------|-------|-------|
| added | `attachments: Attachment[]` | 0–5 images; default `[]` |
| added | `isReopenReason: bool` | `true` only for the comment saved by a re-open; default `false` |
| changed | `body` | now **0**–5,000 chars when at least one image is attached; 1–5,000 otherwise (FR-115). A re-open reason is 10–2,000 chars, always required |

## Changed collection: `users` (`Models/Entities/User.cs`) — US6

| Change | Field | Rules |
|--------|-------|-------|
| removed | `categoryIds: ObjectId[]` | replaced by the single field below |
| added | `categoryId: ObjectId \| null` | the agent's category (FR-146). Always `null` for customers and admins; `null` for an agent only after their category was deleted (FR-147). Index: `categoryId` (replaces the `categoryIds` index). |

**Startup conversion (FR-151)**: `DatabaseInitializer` finds user documents that still have `categoryIds`, keeps the category the user is the (not deleted) default agent of, otherwise the first id, writes it to `categoryId`, removes `categoryIds`, and logs each conversion. It runs on every start but only touches documents that still have the old field.

**Category rules that follow from it**: a category's agents are the users whose `categoryId` equals its id. An existing category's `defaultAgentId` must be one of its agents; deleting a category is refused while agents other than its default agent belong to it (FR-148), and then sets that default agent's `categoryId` to `null`.

## New collection: `notifications` (`Models/Entities/Notification.cs`)

One document per recipient per event.

| Field | Type | Rules |
|-------|------|-------|
| `_id` | ObjectId | |
| `recipientId` | ObjectId | user who sees it |
| `ticketId` | ObjectId | ticket it links to |
| `ticketTitle` | string | copied at creation so the bell needs no join; may become stale if a title ever changes (titles are not editable today) |
| `type` | `NotificationType` | |
| `message` | string | short sentence built by the server, e.g. "Sara replied to your ticket", "Status changed to Resolved", "Ali re-opened a ticket", "A ticket was assigned to you" |
| `actorId` | ObjectId | who caused it (never equal to `recipientId`) |
| `actorName` | string | copied for display |
| `isRead` | bool | default `false` |
| `createdAt` | DateTime (UTC) | |
| `emailedAt` | DateTime (UTC) or null | US8: null until emailed; set even if the send failed, so it is never emailed twice |

**Indexes** (added in `Data/DatabaseInitializer.cs`):

- `{ recipientId: 1, createdAt: -1 }` — bell list and notifications page, newest first.
- `{ recipientId: 1, isRead: 1 }` — unread count, mark all as read.
- `{ isRead: 1, emailedAt: 1, createdAt: 1 }` — US8: the background check's search for unread, not yet emailed notifications older than the delay.

**Startup step (FR-158)**: notifications stored before US8 have no `emailedAt` field; `DatabaseInitializer` sets it to the start time, so they are never emailed. New notifications always store the field (as null), so after the first start this finds nothing.

## Ticket lifecycle (replaces 001 FR-015)

```text
           agent/admin          agent/admin          automatic, 7 days after resolvedAt (US9)
  Open ───────────────► InProgress ─────────► Resolved ──────────────────────────► Closed (final)
                            ▲                    │
                            │ agent/admin        │ customer, within the 7 days
                            │                    ▼ (+ reason)
                            └──────────────── Reopened
```

| From | To | Who | Extra |
|------|----|-----|-------|
| Open | InProgress | assigned agent or admin | |
| InProgress | Resolved | assigned agent or admin | sets `resolvedAt` |
| Resolved | Closed | **automatic only** (background job, actor "System"), once 7 days have passed since `resolvedAt` (US9) | sets `closedAt` |
| Resolved | Reopened | the ticket's customer, before `resolvedAt` + 7 days | reason comment required; sets `reopenedAt` |
| Reopened | InProgress | assigned agent or admin | |

Everything else → `422 invalid_transition` with `allowedNext`; a re-open after the 7 days or of a Closed ticket →
`422 reopen_period_ended`. Every time a ticket becomes Resolved, `resolvedAt` is set again, so a new 7-day period
starts (FR-166).

## Who can do what on a ticket (changes only)

`TicketPermissionsDto` gains **`canReopen`**: `true` when the user is the ticket's customer, the status is
Resolved, and the 7 days since `resolvedAt` have not passed (US9); and **`reopenUntil`**: that deadline (customer
only, Resolved only).

| Action | Open | InProgress | Resolved | Closed | Reopened |
|--------|------|-----------|----------|--------|----------|
| Comment (customer, assigned agent, admin) | ✅ | ✅ | ❌ | ❌ | ✅ |
| Re-open (customer) | ❌ | ❌ | ✅ within 7 days | ❌ | ❌ |
| Change status (assigned agent, admin) | → InProgress | → Resolved | — (closes automatically) | — | → InProgress |

## Who is told about what

| Event | Notification (bell) |
|-------|---------------------|
| Ticket created | assigned agent |
| Status changed by agent/admin | customer |
| Re-opened by customer | assigned agent |
| Comment by customer | assigned agent |
| Comment by agent/admin | customer |
| Reassigned | new assigned agent |

**Email follows the bell (US8)**: a notification still unread `App:EmailDelayMinutes` (60) minutes after it was
created is emailed to its recipient, together with all their other unread, not yet emailed notifications, in one
"Updates" email (contracts/emails.md). Read notifications are never emailed.

The actor is never notified or emailed. Admins are not notified about tickets that are not assigned to them.

## Validation summary

| Input | Rule | Where checked |
|-------|------|---------------|
| images (any post) | ≤ 5 files; each 1 B – 5 MB; JPEG/PNG by file signature | `Helpers/Attachments/ImageFileRules` (server), `client/src/utils/validation.js` (browser) |
| comment | text 1–5,000 chars, or empty text with ≥ 1 image | `AddCommentRequest` + `TicketService` |
| re-open reason | 10–2,000 chars after trimming | `ReopenTicketRequest` data annotations + trim check in `TicketService` |
| ticket title / description | unchanged (1–150 / 1–5,000) | unchanged |
