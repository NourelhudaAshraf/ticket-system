# Research: Re-open Status, Image Attachments, Status Emails & Live Notifications

**Feature**: [spec.md](spec.md) | **Plan**: [plan.md](plan.md)

Numbering continues from `specs/001-support-ticket-system/research.md` (R1–R17), so decisions can be
cited without ambiguity.

---

## R18 — Re-open as a status, not a new ticket

- **Decision**: Add `Reopened` to `TicketStatus` (stored as the text `"Reopened"`, shown as "Re-opened").
  A dedicated endpoint `POST /tickets/{id}/reopen` takes the reason (+ optional images). The service
  saves the reason as a `Comment` with `IsReopenReason = true`, then sets the status. Transitions live in
  `Helpers/Tickets/TicketRules.AllowedNext` (agent/admin moves) plus a separate `CanReopen` rule
  (customer move), because the two are performed by different people with different inputs.
- **Rationale**: The generic `POST /status` takes only a status; re-open needs a mandatory reason and
  attachments, and is performed by the customer, who never has `CanChangeStatus`. A separate endpoint keeps
  each action's rules obvious.
- **Order of writes**: comment first, then status. There are no transactions (constitution IV); if the
  status update fails after the comment was saved, the customer sees their reason in the conversation and
  can retry — the retry sees the ticket still Resolved/Closed and succeeds. The opposite order could leave a
  Re-opened ticket with no reason.
- **Double submit**: the status update is conditional (`status ∈ {Resolved, Closed}` in the filter), so
  only one of two simultaneous re-opens wins; the loser gets `invalid_transition` (spec edge case).
- **Old data**: `RelatedTicketId` is deleted from the `Ticket` class. The existing
  `IgnoreExtraElementsConvention` lets old documents still load; no migration.
- **Alternatives**: reusing `POST /status` with an optional `reason` field (rejected: mixes two roles'
  rules in one action); keeping follow-up tickets as well (rejected by the spec).

## R19 — Real-time updates: ASP.NET Core SignalR

- **Decision**: Use SignalR. The server part ships inside the ASP.NET Core shared framework (no NuGet
  package). The client uses the official `@microsoft/signalr` npm package. One hub,
  `Controllers/Hubs/NotificationHub` (a hub is part of the thin HTTP layer, like a controller), mapped
  at `/hubs/notifications`.
- **Who gets what**:
  - **Per user**: `Clients.User(userId)`. SignalR's default user id comes from the `NameIdentifier`
    claim, which the cookie sign-in already sets, so every tab of the same user receives the message.
  - **Per open ticket**: the client calls `JoinTicket(ticketId)` when a ticket page opens. The hub asks
    `TicketService` whether the caller may see the ticket (the same `CanView` rule as the REST API) and only
    then adds the connection to the group `ticket:{id}`. `LeaveTicket` on page leave; groups are also
    dropped automatically on disconnect.
- **Payloads stay minimal**: the ticket-group message is only `{ ticketId, kind }`. The page then
  re-fetches `GET /tickets/{id}`, so permissions and visibility are always computed by the normal REST
  path — the hub never sends ticket content.
- **Auth**: the hub has `[Authorize]`; the `ts_auth` cookie is sent with the WebSocket handshake because
  the client and API share an origin (Vite proxy in dev). The Vite proxy entry for `/hubs` needs
  `ws: true`.
- **Reconnect**: `withAutomaticReconnect()`; on `onreconnected` the client re-joins the open ticket
  group, re-fetches the unread count, and reloads the open ticket (FR-137).
- **Scale**: one API instance, so no backplane (Redis) is needed. A second instance would require one —
  noted, not built (YAGNI).
- **Alternatives**: polling every few seconds (rejected: wasteful and slower than the 5 s target at
  scale); Server-Sent Events (no built-in groups/user targeting, more custom code); third-party push
  services (extra account and cost).

## R20 — Notifications are stored, then pushed

- **Decision**: New collection `notifications`, one document per recipient per event. The service
  inserts first, then pushes `notificationCreated` with the saved notification and the new unread count. A
  failed push is logged and ignored — the notification is in the database, and the bell re-reads it on
  next load or reconnect (spec story 4 scenario 6).
- **Recipients** (FR-130/131, clarification 3) are computed by a static, DB-free helper
  `Helpers/Notifications/NotificationRecipients` from the ticket, the event type and the actor, so the
  rules are readable in one place:
  - comment by customer → assigned agent; comment by agent/admin → customer;
  - status change → customer; re-open → assigned agent;
  - assignment (create or reassign) → the new assigned agent;
  - the actor is always removed; admins get nothing unless they are the assigned agent (they never are,
    because only Agents can be assigned — so in practice admins get no notifications).
- **Indexes**: `{ recipientId, createdAt: -1 }` for the list; `{ recipientId, isRead }` for the count.
- **Retention**: kept forever in this version (spec assumption).

## R21 — Image storage: Cloudinary, uploaded by the API

- **Decision**: The API receives the files (multipart), validates them, and uploads them to Cloudinary
  with the official `CloudinaryDotNet` NuGet package. The browser never talks to Cloudinary directly
  and never sees the API secret. Credentials go in configuration section `Cloudinary`
  (`CloudName`, `ApiKey`, `ApiSecret`) — user secrets in development.
- **Privacy (FR-114)**: images are uploaded with delivery type **`authenticated`** into a folder
  `tickets/{ticketId}`, with a random public id. Such assets can only be fetched through a **signed URL**.
  The API builds signed URLs only inside responses to users who passed the ticket's `CanView` check, so a
  user without access never receives a working URL.
  - Accepted trade-off: a signed URL does not expire, so someone who was given one could share it. Making
    URLs expire needs Cloudinary's token-based auth (paid add-on) or streaming every image through the API;
    both are more than this learning app needs.
- **Atomicity (FR-116)**: validate all files first (no upload if any fails). Then upload one by one; if
  any upload fails, delete the ones already uploaded and answer `503 upload_failed`. If the database insert
  fails after uploads, delete them as well (best effort, logged).
- **Upload before the ticket exists**: for a new ticket, the API generates the ticket's `ObjectId`
  itself before uploading, so the folder name is known.
- **Alternatives**: browser uploads directly to Cloudinary with a signed upload preset (rejected: the
  server could not check the file content before it is stored, which constitution II requires); MongoDB
  GridFS (rejected: owner chose Cloudinary).

## R22 — File validation

- **Decision**: A static helper `Helpers/Attachments/ImageFileRules` checks, in this order, for each
  file: count ≤ 5 per post; size ≤ 5 MB (5 × 1024 × 1024 bytes) and > 0; **content** starts with the JPEG
  signature `FF D8 FF` or the PNG signature `89 50 4E 47 0D 0A 1A 0A`. The file name extension and the
  browser's `Content-Type` are not trusted. Every failure becomes a `validation_failed` error under the
  field `images`, with one message per bad file that names it, e.g.
  `"photo.gif is not allowed. Only JPG and PNG images can be attached."`
- **Request size**: the multipart actions get `[RequestSizeLimit(30 MB)]` and
  `[RequestFormLimits(MultipartBodyLengthLimit = 30 MB)]` (5 × 5 MB + text), so oversized requests are
  cut off before they are buffered.
- **Client mirror**: the same checks (type by `file.type` and extension, size, count) run in the browser
  for instant feedback; the server remains the source of truth (FR-113).

## R23 — Multipart requests replace JSON for create, comment, and re-open

- **Decision**: `POST /tickets`, `POST /tickets/{id}/comments`, and the new `POST /tickets/{id}/reopen`
  accept `multipart/form-data` (`[FromForm]` request records + `IFormFileCollection images`). Text fields
  keep their names, so validation messages and data annotations stay the same.
- **Versioning**: this changes two existing request formats in place under `/api/v1` instead of adding
  `/api/v2`. Justified in the plan's Complexity Tracking: the API has no released consumers; the React
  client in the same repository is updated in the same change.
- **Alternatives**: a separate `POST /attachments` upload step returning ids to reference later (rejected:
  creates orphaned uploads when the user abandons the form and needs a clean-up job, which the
  constitution says not to add); base64 images inside JSON (rejected: ~33 % larger and fully buffered in
  memory).

## R24 — Email: one card template, kept as an HTML file

- **Decision**: One HTML file, `Services/Email/Templates/card.html`, compiled into the assembly as an
  **embedded resource** (so it is always found, whatever the working directory). It uses table-based
  layout with inline styles (what email clients render reliably) and `{{Placeholder}}` tokens:
  `{{Title}}`, `{{Greeting}}`, `{{Message}}`, `{{SummaryRows}}`, `{{ButtonText}}`, `{{ButtonUrl}}`,
  `{{Note}}`, `{{Year}}`.
- A static helper `Helpers/Email/EmailTemplate` loads the file once and replaces tokens. Every value is
  HTML-encoded before insertion except `{{SummaryRows}}`, which the helper itself builds from encoded
  values (FR-124). Multi-line text (comment previews, re-open reasons) has its line breaks turned into
  `<br>` after encoding.
- `EmailService` keeps writing subject + plain text + HTML for every email; the three account emails and
  the new ticket emails all go through the template (FR-123).
- **Sending**: unchanged rule (constitution, FR-125): awaited right after the save, failures logged, no
  retry. A ticket action can send up to two emails (e.g. create → customer + agent); they are sent one
  after another.
- **Alternatives**: Razor views / a templating library (rejected: new dependency for one layout); keeping
  inline C# strings (rejected by the request "add it in html template").

## R25 — One place that reacts to ticket events

- **Decision**: After each successful save, `TicketService` calls a new
  `Services/Tickets/TicketEventPublisher` with what happened (`Created`, `StatusChanged`, `Reopened`,
  `Commented`, `Assigned`), the ticket, the actor, and extras (comment text, reason). The publisher:
  1. creates notifications (`NotificationService`) — which pushes to bells;
  2. sends the matching emails (`EmailService`);
  3. pushes `ticketChanged` to the ticket's group.
  Every step is wrapped so that a failure is logged and never fails the user's action.
- **Rationale**: keeps `TicketService` focused on the ticket rules and gives every event the same
  three side effects in one readable file.
- **Who gets which email** (FR-120–122, clarification 2) lives in the static helper
  `Helpers/Email/TicketEmailRecipients`, next to the notification recipient rules in R20.

## R26 — Front-end structure for live updates and forms

- **Decision**:
  - `client/src/realtime/RealtimeProvider.jsx` opens one hub connection after sign-in, closes it on sign
    out, and exposes `subscribe(event, handler)` and `joinTicket/leaveTicket` through a context hook.
  - `client/src/features/notifications/` holds `NotificationBell.jsx` (header button, count badge,
    dropdown with the latest 20, "Mark all as read") and `NotificationsPage.jsx` (`/notifications`, older
    ones, paged).
  - `client/src/features/tickets/hooks/useTicketLive.js` joins the ticket group and calls `reload()`
    when `ticketChanged` arrives for that ticket.
  - `client/src/utils/validation.js` holds shared rules and messages (email, password, title,
    description, comment, reason, images) so every form uses the same wording (FR-140), and a helper
    `applyServerErrors(error, setError, fields)` that puts server field errors next to fields and returns
    the rest for a form-level summary (FR-141).
  - `client/src/components/ui/ImagePicker.jsx` (choose/drag images, thumbnails, remove, inline errors)
    and `ImageGallery.jsx` (thumbnails that open full size in the existing `Modal`).
- Forms validate `onTouched` (on leaving a field, then live while fixing), matching FR-140.
