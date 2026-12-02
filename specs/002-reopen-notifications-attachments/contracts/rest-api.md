# REST API Contract Changes

**Feature**: [../spec.md](../spec.md) | **Data model**: [../data-model.md](../data-model.md)

Changes on top of `specs/001-support-ticket-system/contracts/rest-api.md`. All conventions there still
apply (base path `/api/v1`, cookie auth, `{ code, message, errors? }` errors, paging shape).

## Error codes

| HTTP | `code` | When | Status |
|------|--------|------|--------|
| 400 | `validation_failed` | now also for images: `errors.images: ["photo.gif is not allowed. Only JPG and PNG images can be attached.", ...]` and for the re-open reason: `errors.reason` | extended |
| 413 | `request_too_large` | the whole upload is bigger than 30 MB | new |
| 422 | `invalid_transition` | also when re-opening a ticket that is not Resolved (e.g. a second simultaneous re-open) | extended |
| 422 | `ticket_read_only` | message changes to "Resolved and closed tickets cannot be commented on. Re-open the ticket to continue." | changed |
| 503 | `upload_failed` | image storage was unavailable; nothing was saved, try again | new |
| 422 | `category_has_agents` | deleting a category that still has agents other than its default agent (US6) | new |
| 422 | `reopen_period_ended` | re-opening a Closed ticket, or a Resolved one whose 7 days have passed (US9): "This ticket can no longer be re-opened. Please submit a new ticket." | new |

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
- `permissions` adds `canReopen: boolean` and `reopenUntil` (US9).

### `TicketPermissionsDto` (changed)

```json
{ "canView": true, "canComment": false, "canChangeStatus": false, "allowedNextStatuses": [],
  "canEditPriority": false, "canReassign": false, "canReopen": true,
  "reopenUntil": "2026-12-07T10:15:00Z" }
```

`reopenUntil` (US9): for the ticket's customer on a Resolved ticket, `resolvedAt` + 7 days — the last moment
the ticket can be re-opened and when it closes automatically. `null` otherwise.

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

Customer who owns the ticket only. Ticket must be `Resolved`, and less than 7 days must have passed since
`resolvedAt` (US9).

| Part | Type | Rules |
|------|------|-------|
| `reason` | text | required, 10–2,000 after trimming |
| `images` | file × n | optional, 0–5 |

→ `200` `TicketDetailDto` (status `Reopened`, the reason as the newest comment with
`isReopenReason: true`). Errors: `400` (reason/images), `403` (not the customer), `404`, `413`,
`422 invalid_transition` (not Resolved, e.g. already re-opened), `422 reopen_period_ended` (Closed, or the
7 days have passed), `503 upload_failed`.

### `POST /tickets/{id}/status` (changed rules only)

`Reopened → InProgress` is now allowed for the assigned agent or an admin. `Reopened` itself can **not**
be set here (use `/reopen`) → `422 invalid_transition`.

US9: `Closed` can no longer be set here either; `Resolved` has no next status (`allowedNext: []`). Resolved
tickets are closed automatically 7 days after `resolvedAt` by the API's background job.

### `GET /tickets` (changed values only)

`status` filter accepts `Reopened`. Response items may have `status: "Reopened"`.

US10:
- `status` (and `priority`) may be repeated to filter by several values: `?status=Open&status=InProgress&status=Reopened`.
- `scope=mine` (customers) now honours `categoryId`: it narrows the customer's own tickets to that category. Results are still limited to the caller's own tickets.
- `createdFrom` / `createdTo` work for every scope (`mine`, `assigned`, `category`, `all`).

### `GET /dashboard` (changed values only)

`byStatus` includes `Reopened`.

## One category per agent (US6)

### `POST /tickets/{id}/assign` (changed)

Body is `{ "agentId": "..." }` only. The ticket's category becomes the agent's category. `422 agent_not_eligible` when the user is not an agent, has no category, or their category is deleted.

### `GET /tickets?scope=category` (changed rules)

Lists the agent's own category. A `categoryId` that is not their category is 403; an agent with no category gets an empty page.

### Users (`/admin/users`) (changed)

- `CreateUserRequest` / `UpdateUserRequest`: `categoryIds: string[]` becomes `categoryId: string | null`. Required for agents (`400 validation_failed`, `errors.categoryId: ["Choose a category for this agent."]`); ignored (stored as `null`) for other roles.
- `UserDto`: `categoryIds` becomes `categoryId: string | null`.
- A category's default agent cannot change category or role: `422 agent_is_default`.
- US10: `GET /admin/users` without `role` returns every user (the "All users" tab); `POST /admin/users` accepts `role: "Admin"` ("Invite admin"), with `categoryId` ignored. An admin cannot remove their own Admin role (`400 validation_failed`, `errors.role`).

### `GET /agents?categoryId=` (changed shape)

`AgentDto` = `{ id, name, categoryId: string | null, categoryName: string | null, isDefaultAgent: boolean }`. With `categoryId`, only that category's agents.

### Categories (changed rules)

- `POST /categories`: the default agent must have no category, or not be the default agent of their current one (`422 agent_is_default`); they move into the new category.
- `PUT /categories/{id}`: the default agent must already be in this category (`422 agent_not_eligible`).
- `DELETE /categories/{id}`: `422 category_has_agents` while agents other than the default agent belong to it; on success the default agent is left with no category.

## Restoring a deleted category (US7)

### `POST /categories` (new error)

`409 category_deleted_exists` when the name (ignoring case and surrounding spaces) belongs to a **deleted** category. Nothing is saved. The body carries the id to restore:

```json
{ "code": "category_deleted_exists",
  "message": "A deleted category with this name already exists. Do you want to restore it?",
  "categoryId": "665f…" }
```

A name used by a category that is not deleted still answers `409 name_taken`.

### `POST /categories/{id}/restore` (new, admin)

Body: `{ "defaultAgentId": "..." }` (required). Brings the deleted category back with its old id and name and its tickets; the default agent must meet the create rule (no category, or not the default agent of their current one) and moves into it.

→ `200` `CategoryDto`. Errors: `400 validation_failed` (missing agent), `404 not_found` (no such category, or it is not deleted), `422 agent_not_eligible` (not an agent), `422 agent_is_default` (they lead another category).

### `GET /categories?includeDeleted=true` (new parameter, FR-155)

Admins only (`403 forbidden` for anyone else). Returns deleted categories as well, sorted by name. Every `CategoryDto` now has `isDeleted: boolean` (always `false` without the parameter). Without the parameter the list is unchanged: active categories only.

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
