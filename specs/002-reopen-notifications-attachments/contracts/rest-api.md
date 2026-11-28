# REST API Contract Changes

**Feature**: [../spec.md](../spec.md) | **Data model**: [../data-model.md](../data-model.md)

Changes on top of `specs/001-support-ticket-system/contracts/rest-api.md`. All conventions there still
apply (base path `/api/v1`, cookie auth, `{ code, message, errors? }` errors, paging shape).

## Error codes

| HTTP | `code` | When | Status |
|------|--------|------|--------|
| 400 | `validation_failed` | now also for images: `errors.images: ["photo.gif is not allowed. Only JPG and PNG images can be attached.", ...]` and for the re-open reason: `errors.reason` | extended |
| 413 | `request_too_large` | the whole upload is bigger than 30 MB | new |
| 422 | `invalid_transition` | also when re-opening a ticket that is not Resolved/Closed (e.g. a second simultaneous re-open) | extended |
| 422 | `ticket_read_only` | message changes to "Resolved and closed tickets cannot be commented on. Re-open the ticket to continue." | changed |
| 503 | `upload_failed` | image storage was unavailable; nothing was saved, try again | new |

## Shared shapes

### `AttachmentDto`

```json
{ "fileName": "screen.png", "contentType": "image/png", "sizeBytes": 183422,
  "width": 1280, "height": 720,
  "url": "https://res.cloudinary.com/.../authenticated/s--sig--/tickets/....png",
  "thumbnailUrl": "https://res.cloudinary.com/.../authenticated/s--sig--/c_fill,w_320,h_240/tickets/....png" }
```

`url` and `thumbnailUrl` are signed and only appear in responses to users who may view the ticket.

### `CommentDto` (changed)

Adds `attachments: AttachmentDto[]` and `isReopenReason: boolean`. `body` may be `""` when attachments exist.

### `TicketDetailDto` (changed)

- adds `attachments: AttachmentDto[]` (description images) and `reopenedAt: string | null`;
- removes `relatedTicketId`;
- `status` may be `"Reopened"`;
- `permissions` adds `canReopen: boolean`.

### `TicketPermissionsDto` (changed)

```json
{ "canView": true, "canComment": false, "canChangeStatus": false, "allowedNextStatuses": [],
  "canEditPriority": false, "canReassign": false, "canReopen": true }
```

## Ticket endpoints

### `POST /tickets` — create (changed: multipart)

`Content-Type: multipart/form-data`

| Part | Type | Rules |
|------|------|-------|
| `title` | text | required, 1–150 |
| `description` | text | required, 1–5,000 |
| `categoryId` | text | required |
| `priority` | text | optional, `Low`/`Medium`/`High`/`Urgent`, default `Medium` |
| `images` | file (repeat the part for each file) | optional, 0–5, JPG/PNG, ≤ 5 MB each |

`relatedTicketId` is **removed** (ignored if sent). → `201` `TicketDetailDto`. Errors: `400`, `403`
(`forbidden`, `email_not_verified`), `413`, `422 category_deleted`, `503 upload_failed`.

### `POST /tickets/{id}/comments` — add comment (changed: multipart)

| Part | Type | Rules |
|------|------|-------|
| `body` | text | 0–5,000; required (≥ 1 non-space char) when no images |
| `images` | file × n | optional, 0–5 |

→ `201` `CommentDto`. Errors: `400`, `403`, `404`, `413`, `422 ticket_read_only`, `503 upload_failed`.

### `POST /tickets/{id}/reopen` — re-open (new)

Customer who owns the ticket only. Ticket must be `Resolved` or `Closed`.

| Part | Type | Rules |
|------|------|-------|
| `reason` | text | required, 10–2,000 after trimming |
| `images` | file × n | optional, 0–5 |

→ `200` `TicketDetailDto` (status `Reopened`, the reason as the newest comment with
`isReopenReason: true`). Errors: `400` (reason/images), `403` (not the customer), `404`, `413`,
`422 invalid_transition` (not Resolved/Closed), `503 upload_failed`.

### `POST /tickets/{id}/status` (changed rules only)

`Reopened → InProgress` is now allowed for the assigned agent or an admin. `Reopened` itself can **not**
be set here (use `/reopen`) → `422 invalid_transition`.

### `GET /tickets` (changed values only)

`status` filter accepts `Reopened`. Response items may have `status: "Reopened"`.

### `GET /dashboard` (changed values only)

`byStatus` includes `Reopened`.

## Notification endpoints (new)

All require a signed-in user and only ever touch the caller's own notifications.

### `GET /notifications?page=1&pageSize=20`

→ `200`

```json
{ "items": [ { "id": "...", "ticketId": "...", "ticketTitle": "Cannot log in",
               "type": "Commented", "message": "Sara replied to your ticket",
               "actorName": "Sara", "isRead": false, "createdAt": "2026-11-28T10:15:00Z" } ],
  "page": 1, "pageSize": 20, "totalCount": 42, "unreadCount": 3 }
```

Newest first. `pageSize` max 100.

### `GET /notifications/unread-count`

→ `200 { "unreadCount": 3 }`

### `POST /notifications/{id}/read`

Marks one notification read. → `200 { "unreadCount": 2 }`. `404` if it is not the caller's.

### `POST /notifications/read-all`

→ `200 { "unreadCount": 0 }`
