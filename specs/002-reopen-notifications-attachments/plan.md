# Implementation Plan: Re-open Status, Image Attachments, Status Emails & Live Notifications

**Branch**: `002-reopen-notifications-attachments` | **Date**: 2026-11-28 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `/specs/002-reopen-notifications-attachments/spec.md`

## Summary

Replace the follow-up ticket flow with a **Re-opened** status: the customer re-opens a Resolved or
Closed ticket with a required reason, which is saved as a labelled comment, and the agent moves the
ticket back to In Progress. Add **JPG/PNG image attachments** (up to 5 per post, 5 MB each, checked by the
file's real content) to new-ticket descriptions, comments and re-open reasons. The images are stored in
**Cloudinary** as authenticated assets and served through signed URLs only to users who can see the
ticket. Send **ticket emails** on creation, every status change, re-open, reassignment and agent replies.
All emails, including the account emails, use one shared HTML card template. Add **live notifications**
with ASP.NET Core SignalR: notifications are saved in a new collection and pushed to the user's bell, and
open ticket pages reload when someone else changes the ticket. On the front end: shared, descriptive
validation messages, a redesigned register page, a conversation section that only appears when there are
comments, and clearer comment-box titles.

Technical approach: everything stays inside the single `API` project and `client/`. `TicketService`
keeps all ticket rules. After each save it calls a new `TicketEventPublisher`, which creates
notifications, sends emails and pushes the live update; each of those steps logs failures and never
fails the action. DB-free rules (recipients, file checks, email template filling) live in `Helpers/`.
Details and alternatives are in [research.md](research.md) R18–R26.

## Technical Context

**Language/Version**: C# on .NET 10 (nullable enabled); JavaScript (ES2023, JSX) on Node.js 24 LTS

**Primary Dependencies**: existing ASP.NET Core 10, MongoDB.Driver 3.13, MailKit 4.18; **new**:
ASP.NET Core SignalR (part of the shared framework, no package), **CloudinaryDotNet** (NuGet).
Client: existing React 19, React Router 8, axios, React Hook Form, Tailwind 4; **new**:
**@microsoft/signalr** (npm)

**Storage**: MongoDB Atlas (new `notifications` collection; `tickets` and `ticketComments` gain embedded
attachments); Cloudinary for image files

**Testing**: none automated (constitution); manual [quickstart.md](quickstart.md) S1–S6, ESLint + no-px check

**Target Platform**: single API instance (Linux/Windows), current desktop and mobile browsers

**Project Type**: Web application (REST API + SignalR hub + React SPA)

**Performance Goals**: bell and open-ticket updates within 5 s for 95% of events (SC-103); ticket
list/detail p95 stays under 2 s (001 SC-003)

**Constraints**: email and push failures never fail the user's action; no queues, background jobs, or
transactions; images ≤ 5 MB × 5 per post; rem-only, mobile-first UI from 20rem; one API instance (no
SignalR backplane)

**Scale/Scope**: as 001 (~100k tickets, ~500 concurrent users); +1 collection, +1 hub, +5 endpoints,
+1 changed endpoint, ~10 new emails/notification types, ~8 changed screens

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.* Checked against constitution v5.0.0.

| Principle | Gate | Pre-research | Post-design |
|-----------|------|--------------|-------------|
| I. Simple Single-Project Structure | One `API` project, plain folders; rules only in services; controllers thin and never touching `Data/`; client does not own rules | ✅ | ✅ Hub lives in `Controllers/Hubs/` and calls `TicketService` for its one check. Rules sit in `TicketService` + static `Helpers/` (the existing deviation recorded in 001: DB-free rules in `Helpers/`). Email template file sits in `Services/Email/Templates/`. No new projects. Client mirrors the image/text rules only for feedback. |
| II. Security & RBAC | Server checks for every action and record; uploads checked for size, type, count before storing, not served from an executable path; no secrets in repo; no sensitive logs | ✅ | ✅ `/reopen` checks ownership + status. `JoinTicket` uses the same `CanView` rule. Bell endpoints are filtered by `recipientId`. Images are validated by file signature, size and count **before** upload, stored on Cloudinary as `authenticated` and reached only via signed URLs in permitted responses. Cloudinary secrets live in user secrets. Logs never include email bodies or file contents. |
| III. Consistent API Contracts | REST/JSON + OpenAPI, DTOs, one error format, paging, breaking changes versioned | ⚠️ | ⚠️ New endpoints follow all conventions ([contracts/rest-api.md](contracts/rest-api.md)), and notifications are paged. **Deviation**: `POST /tickets` and `POST /tickets/{id}/comments` change from JSON to multipart, and `relatedTicketId` is removed, in place under `/api/v1`. Justified in Complexity Tracking. Hub contract documented in [contracts/realtime-hub.md](contracts/realtime-hub.md). |
| IV. Simplicity & Observability | Only spec'd features; new libraries justified; built-in first; structured logs; failed notifications logged | ✅ | ✅ SignalR is built in. CloudinaryDotNet and @microsoft/signalr are justified below. No queue, no job, no transactions (write order chosen so failures leave a retry-safe state, R18). Every failed email, push and Cloudinary call is logged with ids only. Notifications are not an audit history (they are per-user messages). |
| V. Learning-First | One file per .NET task with a Why; explain each file | ✅ | ✅ The structure below lists each new or changed .NET file separately, so `tasks.md` can keep one file per task. |
| Stack & Constraints | .NET 10, React JS + Tailwind + axios, MongoDB with indexes in `Data/`, async I/O, email behind interface and sent immediately, rem only | ✅ | ✅ New indexes go in `Data/DatabaseInitializer.cs`. All Cloudinary, DB and email calls are async. The email card is server HTML, so it is outside the front-end no-px rule. New UI uses rem only. |
| Workflow & Quality Gates | Build clean, lint passes, quickstart checked | ✅ | ✅ [quickstart.md](quickstart.md) S1–S6 cover all stories and security spot checks. |

**Result**: PASS with one justified deviation (Principle III, see Complexity Tracking).

## Project Structure

### Documentation (this feature)

```text
specs/002-reopen-notifications-attachments/
├── spec.md
├── plan.md              # This file
├── research.md          # Phase 0: decisions R18–R26
├── data-model.md        # Phase 1: enum/collection changes, lifecycle, who is told what
├── quickstart.md        # Phase 1: setup + validation scenarios S1–S6
├── contracts/
│   ├── rest-api.md      # endpoint and DTO changes, new notification endpoints
│   ├── realtime-hub.md  # SignalR hub methods and events
│   └── emails.md        # card layout and every email
├── checklists/requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Source Code (repository root)

`+` new, `~` changed, `-` removed.

```text
API/
├── API.csproj                                  ~ CloudinaryDotNet package; card.html as EmbeddedResource
├── Program.cs                                  ~ Cloudinary options, AddSignalR, new services, MapHub, upload limits
├── appsettings.json                            ~ empty "Cloudinary" section (values from user secrets)
├── Controllers/
│   ├── TicketsController.cs                    ~ [FromForm] create/comment, new Reopen action, size limits
│   ├── NotificationsController.cs              + list, unread-count, read, read-all
│   └── Hubs/NotificationHub.cs                 + [Authorize] hub: JoinTicket / LeaveTicket
├── DTOs/
│   ├── Attachments/AttachmentDto.cs            +
│   ├── Comments/AddCommentRequest.cs           ~ form fields, body optional when images exist
│   ├── Comments/CommentDto.cs                  ~ attachments, isReopenReason
│   ├── Notifications/NotificationDto.cs        +
│   ├── Notifications/NotificationPageDto.cs    + paged list + unreadCount
│   ├── Notifications/UnreadCountDto.cs         +
│   ├── Tickets/CreateTicketRequest.cs          ~ form fields, relatedTicketId removed
│   ├── Tickets/ReopenTicketRequest.cs          + reason (10–2,000)
│   ├── Tickets/TicketDetailDto.cs              ~ attachments, reopenedAt; relatedTicketId removed
│   └── Tickets/TicketPermissionsDto.cs         ~ canReopen
├── Data/
│   ├── MongoDbContext.cs                       ~ Notifications collection
│   └── DatabaseInitializer.cs                  ~ notifications indexes
├── Helpers/
│   ├── Attachments/ImageFileRules.cs           + count / size / JPEG-PNG signature checks
│   ├── Email/EmailTemplate.cs                  + loads card.html once, fills encoded tokens
│   ├── Email/TicketEmailRecipients.cs          + who gets which ticket email
│   ├── Notifications/NotificationRecipients.cs + who gets which notification
│   └── Tickets/
│       ├── TicketRules.cs                      ~ Reopened transitions, CanComment, CanReopen
│       └── TicketMapper.cs                     ~ attachments (with signed URLs), isReopenReason, reopenedAt
├── Models/
│   ├── Entities/Attachment.cs                  + embedded image info
│   ├── Entities/Comment.cs                     ~ attachments, isReopenReason
│   ├── Entities/Notification.cs                +
│   ├── Entities/Ticket.cs                      ~ attachments, reopenedAt; RelatedTicketId removed
│   ├── Enums/NotificationType.cs               +
│   └── Enums/TicketStatus.cs                   ~ Reopened
├── Services/
│   ├── Attachments/IImageStorage.cs            + upload / delete / signed URL (interface, like IEmailSender)
│   ├── Attachments/CloudinaryImageStorage.cs   + Cloudinary implementation
│   ├── Attachments/AttachmentService.cs        + validate → upload all → roll back on failure
│   ├── Common/AppException.cs                  ~ UploadFailed, RequestTooLarge; TicketReadOnly message
│   ├── Email/EmailService.cs                   ~ all emails through the card; 6 ticket emails
│   ├── Email/Templates/card.html               + the shared HTML card
│   ├── Notifications/NotificationService.cs    + create + push, list, count, mark read
│   ├── Settings/CloudinaryOptions.cs           + "Cloudinary" section
│   └── Tickets/
│       ├── TicketService.cs                    ~ attachments on create/comment, ReopenAsync, follow-up code removed, calls publisher
│       └── TicketEventPublisher.cs             + notifications + emails + ticketChanged push per event

client/
├── package.json                                ~ @microsoft/signalr
├── vite.config.js                              ~ proxy /hubs with ws: true
└── src/
    ├── App.jsx / main.jsx                      ~ wrap signed-in area in RealtimeProvider
    ├── routes.jsx                              ~ /notifications
    ├── api/tickets.js                          ~ FormData for create/comment, reopenTicket
    ├── api/notifications.js                    +
    ├── realtime/RealtimeProvider.jsx           + one hub connection per signed-in user
    ├── realtime/useRealtime.js                 + context hook
    ├── utils/validation.js                     + shared rules/messages, applyServerErrors
    ├── utils/format.js                         ~ relative time ("5 minutes ago")
    ├── components/
    │   ├── Layout.jsx                          ~ NotificationBell in header
    │   ├── StatusBadge.jsx                     ~ Reopened → "Re-opened"
    │   └── ui/ImagePicker.jsx, ui/ImageGallery.jsx, ui/FormErrorSummary.jsx   +
    ├── features/
    │   ├── auth/RegisterPage.jsx               ~ redesign, password checklist
    │   ├── auth/*Page.jsx                      ~ shared validation messages
    │   ├── admin/** (forms, StatusBreakdown)   ~ messages; Re-opened in dashboard
    │   ├── notifications/NotificationBell.jsx  +
    │   ├── notifications/NotificationsPage.jsx +
    │   └── tickets/
    │       ├── NewTicketPage.jsx               ~ images; follow-up banner removed
    │       ├── TicketDetailPage.jsx            ~ live reload, conversation only if comments, re-open entry, description images
    │       ├── hooks/useTicketLive.js          +
    │       └── components/
    │           ├── Conversation.jsx            ~ chat-style bubbles, own vs others, role badge, images, re-open label
    │           ├── CommentForm.jsx             ~ role-based title, images
    │           ├── ReopenDialog.jsx            + reason + images
    │           ├── TicketActions.jsx           ~ Re-opened label
    │           └── TicketList.jsx              ~ Re-opened filter
```

**Structure Decision**: Same layout as 001: one `API` project with plain folders and the React app in
`client/`. New files follow the existing area subfolders (namespace matches folder; no `Options`
namespace).

**Update (2026-11-30)**: `Services/` holds business logic only. Technical plumbing that talks to outside
systems moved to a new `Infrastructure/` folder: `Infrastructure/Data/` (MongoDbContext, DatabaseInitializer;
formerly `Data/`), `Infrastructure/Settings/` (AppOptions, SmtpOptions, CloudinaryOptions, MongoOptions),
`Infrastructure/Email/` (IEmailSender, SmtpEmailSender), `Infrastructure/Storage/` (IImageStorage,
CloudinaryImageStorage) and `Infrastructure/Background/` (TicketBackgroundJob). Web-layer plumbing moved from
`Controllers/Infrastructure/` to `Middleware/` (ApiExceptionHandler) and `Extensions/`
(ClaimsPrincipalExtensions). Paths in already-completed tasks keep their old wording.

## Complexity Tracking

| Violation / addition | Why Needed | Simpler Alternative Rejected Because |
|----------------------|------------|--------------------------------------|
| Principle III: `POST /tickets` and `POST /tickets/{id}/comments` switch from JSON to multipart and drop `relatedTicketId` in place under `/api/v1` | Files must travel with the text so a post is all-or-nothing (FR-116), and the follow-up field no longer exists | `/api/v2` would duplicate controllers for an API with no released consumers (the only client ships in the same change). A separate upload endpoint creates orphaned files and would need a clean-up job, which the constitution says not to add. |
| New NuGet package `CloudinaryDotNet` | Owner requires Cloudinary; the SDK handles signed uploads, deletes and signed delivery URLs | Hand-written signed HTTP calls to Cloudinary would be more code to learn and to get right, especially the signature rules. |
| New NuGet packages `Hangfire.AspNetCore` + `Hangfire.Mongo` (2026-12-03; MongoDB.Driver raised to 3.14.1, which Hangfire.Mongo needs) | Scheduled work (daily close, hourly emails) with stored schedules, catch-up after downtime, retries, one run at a time even with several API copies, and a dashboard | The earlier hand-written `BackgroundService` timer worked, but would need its own catch-up, locking for more than one server, and logging to match. Storage reuses our MongoDB database (collections prefixed `hangfire.`), so nothing new to host. |
| New npm package `@microsoft/signalr` | The official client for the built-in SignalR server: reconnect, transports, hub method calls | A raw WebSocket client would mean re-implementing SignalR's protocol. Polling misses the 5 s target efficiently (R19). |
| Live updates at all (SignalR hub) | Spec FR-132/FR-135 require updates without refresh | Polling is wasteful and slower (R19). SignalR is built into ASP.NET Core, so there is no extra server dependency. |
