---
description: "Task list for 002 — Re-open status, image attachments, status emails & live notifications"
---

# Tasks: Re-open Status, Image Attachments, Status Emails & Live Notifications

**Input**: Design documents from `/specs/002-reopen-notifications-attachments/`

**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/](contracts/), [quickstart.md](quickstart.md)

**Tests**: none (constitution: no automated tests in v1). Each phase ends with a manual check from [quickstart.md](quickstart.md).

**Constitution Principle V**: every .NET task changes **exactly one file** and has a **Why**. Implement .NET
tasks one at a time, in order, and explain each file after writing it. React tasks may touch one file each too
but are exempt from the rule.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: can run in parallel (different file, no dependency on an unfinished task)
- **[Story]**: US1 … US5 from [spec.md](spec.md)
- Paths are relative to the repository root (`API/` = back end, `client/` = front end)

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: new packages and configuration used by later phases.

- [X] T001 Add the `CloudinaryDotNet` NuGet package to `API/API.csproj` (run `dotnet add API package CloudinaryDotNet`, latest stable). **Why:** the official Cloudinary SDK for .NET. It uploads images, deletes them and builds signed URLs, so we don't hand-write Cloudinary's signature rules (research R21). The `.csproj` is the project's package list, like `package.json`.
- [X] T002 [P] Add an empty `"Cloudinary": { "CloudName": "", "ApiKey": "", "ApiSecret": "" }` section to `API/appsettings.json`. **Why:** documents the settings the app expects. Real values come from user secrets (already set: `Cloudinary:CloudName`, `Cloudinary:ApiKey`, `Cloudinary:ApiSecret`) and are never committed (constitution II).
- [X] T003 [P] Install `@microsoft/signalr` in `client/package.json` (`cd client; npm install @microsoft/signalr`). Purpose: the official browser client for the SignalR hub (research R19).
- [X] T004 [P] Add a `'/hubs'` entry to the dev proxy in `client/vite.config.js` with the same `target`, `changeOrigin: true`, `secure: false`, plus **`ws: true`**. Purpose: forward the hub's WebSocket to the API so the `ts_auth` cookie is sent (same origin).

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: one place that reacts to every ticket change, and shared front-end validation messages. US1, US2 and US4 plug into the publisher; US1, US3 and US5 use the validation rules.

**⚠️ CRITICAL**: finish this phase before any user story.

- [X] T005 Create `API/Services/Tickets/TicketEvent.cs` containing `public enum TicketEventKind { Created, StatusChanged, Reopened, Commented, Assigned, PriorityChanged }` and `public record TicketEvent(TicketEventKind Kind, Ticket Ticket, CurrentUserInfo Actor, string? Text = null, TicketStatus? PreviousStatus = null)`, where `Text` is the comment body or re-open reason. **Why:** describes "what just happened to a ticket" in one small value, so `TicketService` can hand it to the publisher without knowing who gets emails or notifications (research R25). It lives in `Services/Tickets/` because only ticket services create it.
- [X] T006 Create `API/Services/Tickets/TicketEventPublisher.cs`: a class with primary-constructor `ILogger<TicketEventPublisher>` and `public async Task PublishAsync(TicketEvent ticketEvent)` (no `CancellationToken`, same reason as `EmailService.TrySendAsync`: the change is already saved). For now it only logs `"Ticket event {Kind} on {TicketId} by {UserId}"`. Add a private helper `RunSafelyAsync(string step, Func<Task> action)` that awaits the action and catches and logs any exception with the step name and ticket id. **Why:** the single place where side effects of a ticket change will run: emails in US2, notifications and live pushes in US4. Any failure there is logged and never fails the user's action (FR-125, research R25).
- [X] T007 Register `builder.Services.AddScoped<TicketEventPublisher>();` in `API/Program.cs` next to `TicketService`. **Why:** dependency injection must know the class before `TicketService` can ask for it in its constructor. Scoped means one per request, like the other services.
- [X] T008 In `API/Services/Tickets/TicketService.cs`, inject `TicketEventPublisher publisher` and call `await publisher.PublishAsync(...)` **after** each successful save:
  - `CreateAsync` → `Created`
  - `ChangeStatusAsync` → `StatusChanged` with `PreviousStatus = ticket.Status`
  - `UpdatePriorityAsync` → `PriorityChanged`
  - `AssignAsync` → `Assigned` (only when `request.AgentId != ticket.AssignedAgentId`; a category-only change to the same agent publishes nothing)
  - `AddCommentAsync` → `Commented` with `Text = comment.Body` (load the ticket document already in scope)

  Pass the **updated** ticket. **Why:** connects the existing use cases to the publisher, so later stories add emails and notifications without touching these methods again.
- [X] T009 [P] Create `client/src/utils/validation.js` with the shared react-hook-form rules and messages used by every form (FR-140):
  - `nameRules`: required "Name is required.", max 100 "Name can be up to 100 characters."
  - `emailRules`: required "Email is required.", pattern "Enter a valid email address, like name@example.com."
  - `passwordRules`: required "Password is required.", min 8 / letter / digit "Password must be at least 8 characters and include a letter and a number."
  - `confirmPasswordRules(getValues)`: "Passwords do not match. Type the same password again."
  - `titleRules`: "Title is required (up to 150 characters)."
  - `descriptionRules`: "Description is required (up to 5,000 characters)."
  - `categoryRules`: "Choose the category that best matches your problem."
  - `commentRules(hasImages)`: "Write a message or attach an image."; max "Messages can be up to 5,000 characters."
  - `reopenReasonRules`: trimmed 10–2,000 chars, "Tell us why you are re-opening the ticket (at least 10 characters)." / "The reason can be up to 2,000 characters."
  - `categoryNameRules`: "Category name is required (up to 100 characters)."
  - `IMAGE_RULES = { maxFiles: 5, maxBytes: 5 * 1024 * 1024, types: ['image/jpeg','image/png'], extensions: ['.jpg','.jpeg','.png'] }`
  - `validateImages(files, alreadyChosen = 0)`, which returns `{ accepted, errors }`: the files that pass, and messages such as "photo.gif is not allowed. Only JPG and PNG images can be attached.", "big.png is larger than 5 MB.", "You can attach up to 5 images."
  - `applyServerErrors(error, setError, fieldNames)`, which sets field errors from `error.errors` (mapping `images` too) and returns the messages that matched no field, for a form-level summary (FR-141).

  Purpose: one wording for every form, mirrored from the server rules.

**Checkpoint**: `dotnet build` passes; the app behaves exactly as before (the publisher only logs).

---

## Phase 3: User Story 1 — Customer re-opens a ticket with a reason (Priority: P1) 🎯 MVP

**Goal**: follow-up tickets are gone. A customer re-opens a Resolved or Closed ticket with a reason, the ticket becomes **Re-opened**, and the agent continues it via In Progress.

**Independent Test**: [quickstart.md](quickstart.md) S1 (without the image step).

### Back end

- [X] T010 [US1] Add `Reopened` to `API/Models/Enums/TicketStatus.cs` (after `Closed`, so existing stored values keep their meaning). Update the top comment to the new lifecycle: "Open → InProgress → Resolved → Closed; the customer can re-open Resolved/Closed (→ Reopened), then Reopened → InProgress". **Why:** the status itself (FR-101). Enums are stored as text, so `"Reopened"` is what lands in MongoDB.
- [X] T011 [P] [US1] In `API/Models/Entities/Ticket.cs`, delete the `RelatedTicketId` property and its comment. Add `public DateTime? ReopenedAt { get; set; }` with the comment "Set each time the customer re-opens the ticket". **Why:** the follow-up link no longer exists (FR-106). Old documents that still have `relatedTicketId` load fine because of `IgnoreExtraElementsConvention`. `ReopenedAt` feeds the Details panel.
- [X] T012 [P] [US1] Add `public bool IsReopenReason { get; set; }` to `API/Models/Entities/Comment.cs`, with the comment "true only for the comment saved by a re-open (data-model.md)". **Why:** the conversation must label the re-open reason (FR-103, FR-144) without a separate collection.
- [X] T013 [P] [US1] Remove the `RelatedTicketId` parameter and its comment from `API/DTOs/Tickets/CreateTicketRequest.cs`. **Why:** the request no longer accepts a follow-up reference (FR-106, contracts/rest-api.md).
- [X] T014 [P] [US1] Create `API/DTOs/Tickets/ReopenTicketRequest.cs`: `public record ReopenTicketRequest([Required(ErrorMessage = "Tell us why you are re-opening the ticket.")] [StringLength(2000, MinimumLength = 10, ErrorMessage = "The reason must be 10–2,000 characters.")] string Reason);`. Add a comment saying it arrives as multipart form fields (`[FromForm]`) so images can join it later. **Why:** the re-open input shape with its rule "10–2,000 chars after trimming" (data-model.md). The trim check itself is in the service.
- [X] T015 [P] [US1] Add `bool CanReopen` as the last parameter of `API/DTOs/Tickets/TicketPermissionsDto.cs`. **Why:** the client shows the Re-open button only when the server says it will work (contracts/rest-api.md).
- [X] T016 [P] [US1] In `API/DTOs/Tickets/TicketDetailDto.cs`, remove `string? RelatedTicketId` and add `DateTime? ReopenedAt` after `ClosedAt`. **Why:** matches the changed contract (no follow-up link; show when it was re-opened).
- [X] T017 [P] [US1] Add `bool IsReopenReason` after `Body` in `API/DTOs/Comments/CommentDto.cs`. **Why:** lets the conversation label the reason (FR-144).
- [X] T018 [US1] Update `API/Helpers/Tickets/TicketRules.cs`:
  - `AllowedNext`: add `TicketStatus.Reopened => [TicketStatus.InProgress]`. `Reopened` is never a target here.
  - `CanComment(status)`: also true for `Reopened`.
  - Add `public static bool CanReopen(CurrentUserInfo user, Ticket ticket) => user.Role == UserRole.Customer && ticket.CustomerId == user.UserId && ticket.Status is TicketStatus.Resolved or TicketStatus.Closed;`
  - `GetPermissions`: pass `CanReopen: CanReopen(user, ticket)`, and add `false` to the "cannot view" constructor call.
  - Rewrite the comments that say tickets are never reopened.

  **Why:** the transition table from data-model.md lives in one static, DB-free place, used by both the server checks and the client's buttons (FR-102, FR-104, FR-105).
- [X] T019 [US1] In `API/Helpers/Tickets/TicketMapper.cs`, drop `ticket.RelatedTicketId`, pass `ticket.ReopenedAt` to `TicketDetailDto`, and pass `comment.IsReopenReason` to `CommentDto`. **Why:** keeps the mapper in line with the changed DTOs.
- [X] T020 [P] [US1] In `API/Services/Common/AppException.cs`, change the `TicketReadOnly()` message to "Resolved and closed tickets cannot be commented on. Re-open the ticket to continue." **Why:** the old wording suggested no way forward. Re-open is the way now (contracts/rest-api.md).
- [X] T021 [US1] In `API/Services/Tickets/TicketService.cs`:
  - Delete the `relatedTicketId` block and the `RelatedTicketId =` assignment in `CreateAsync`.
  - Add `public async Task<TicketDetailDto> ReopenAsync(CurrentUserInfo user, string id, ReopenTicketRequest request, CancellationToken cancellationToken = default)`, which:
    1. calls `FindVisibleAsync`;
    2. if `!TicketRules.CanReopen`: throws `AppException.InvalidTransition([])` when the user is the owning customer (wrong status), else `AppException.Forbidden()`;
    3. trims the reason, and throws `AppException.Validation("reason", "Tell us why you are re-opening the ticket (at least 10 characters).")` if it is shorter than 10;
    4. inserts a `Comment` with `IsReopenReason = true`;
    5. runs `FindOneAndUpdateAsync` with filter `Id == id && (Status == Resolved || Status == Closed)` that sets `Status = Reopened`, `ReopenedAt = now`, `UpdatedAt = now`, returning the document after the update;
    6. if that returns null (someone else re-opened first), deletes the comment just inserted and throws `InvalidTransition([])`;
    7. logs `"Ticket {TicketId} re-opened by {UserId}"`;
    8. publishes `TicketEventKind.Reopened` with `Text = reason`;
    9. returns `BuildDetailAsync`.

  **Why:** the re-open use case (FR-102–FR-105). The comment is written first so a failure never leaves a Re-opened ticket without a reason, and the conditional update makes simultaneous re-opens safe (research R18).
- [X] T022 [US1] Add `[HttpPost("{id}/reopen")] public async Task<ActionResult<TicketDetailDto>> Reopen(string id, [FromForm] ReopenTicketRequest request, CancellationToken cancellationToken)` to `API/Controllers/TicketsController.cs`, calling `ticketService.ReopenAsync` and returning `Ok(...)`. Comment: `[FromForm]` reads multipart fields, like `multer` fields in Express. **Why:** exposes `POST /api/v1/tickets/{id}/reopen` (contracts/rest-api.md). The controller stays thin.

### Front end

- [X] T023 [P] [US1] In `client/src/api/tickets.js`, add `reopenTicket(ticketId, { reason, images = [] })`, which builds a `FormData` (append `reason`, then each image as `images`) and posts it to `/tickets/${ticketId}/reopen`. Also remove `relatedTicketId?` from the `createTicket` comment.
- [X] T024 [P] [US1] In `client/src/components/StatusBadge.jsx`, add `Reopened: { label: 'Re-opened', tone: <a tone not used by other statuses> }`. If `client/src/components/ui/Badge.jsx` has no free tone, add one there, such as `purple`, using Tailwind classes only, with no `px`.
- [X] T025 [P] [US1] Add `Reopened: 'Re-opened'` to `STATUS_LABELS` in `client/src/features/tickets/components/TicketActions.jsx`.
- [X] T026 [P] [US1] Add `{ value: 'Reopened', label: 'Re-opened' }` to the status filter options in `client/src/features/tickets/components/TicketList.jsx`.
- [X] T027 [P] [US1] Add a `Reopened` row ("Re-opened", a distinct color) to `client/src/features/admin/components/StatusBreakdown.jsx` so the dashboard shows its count (FR-107).
- [X] T028 [P] [US1] In `client/src/features/tickets/NewTicketPage.jsx`, remove `useSearchParams`, `relatedTo`, the follow-up banner, `relatedTicketId` from the submit, and `'relatedTicketId'` from `FORM_FIELDS`. Update the top comment.
- [X] T029 [US1] Create `client/src/features/tickets/components/ReopenDialog.jsx`. It uses the existing `Modal`, with the title "Re-open this ticket" and the explanation "Tell the agent what is still wrong. Your reason is added to the conversation." It has a `Textarea` labelled "Why are you re-opening it?" using `reopenReasonRules`, with `mode: 'onTouched'`, and Cancel and "Re-open ticket" buttons. On submit it calls `reopenTicket`, then `onReopened(updatedTicket)`. Errors go through `applyServerErrors`, and leftover messages appear in a toast. A `422 invalid_transition` shows "This ticket was already re-opened." and calls `onReopened()`.
- [X] T030 [US1] In `client/src/features/tickets/TicketDetailPage.jsx`:
  - Remove the "Submit a follow-up ticket" `LinkButton` and the "Follow-up to" `Detail`.
  - In the read-only panel, show "This ticket is resolved/closed. If the problem is not fixed, you can re-open it." and, when `ticket.permissions.canReopen`, a "Re-open ticket" button that opens `ReopenDialog`. Its `onReopened` calls `reload()`.
  - Add `{ticket.reopenedAt && <Detail label="Re-opened">…</Detail>}`.
  - Remove the unused `Link` and `LinkButton` imports.

**Checkpoint**: quickstart S1 steps 1–3, 5–8 pass (the image in step 4 comes with US3). The MVP is shippable.

---

## Phase 4: User Story 2 — Status and assignment emails (Priority: P1)

**Goal**: one card-style HTML template for every email, plus the ticket emails from [contracts/emails.md](contracts/emails.md).

**Independent Test**: [quickstart.md](quickstart.md) S2.

- [X] T031 [US2] Create `API/Services/Email/Templates/card.html`, a full HTML email document:
  - Layout: a centered table at most 600 px wide, inline styles only, system font stack, light grey page background, white rounded card.
  - Header band "Ticket System" (indigo).
  - Tokens: `{{Title}}`, `{{Greeting}}`, `{{Message}}`, `{{QuoteBlock}}`, `{{SummaryRows}}`, `{{ButtonText}}`, `{{ButtonUrl}}`, `{{Note}}`, `{{Year}}`.
  - Bulletproof button: a table cell with background color and a link.
  - Footer: "You are receiving this because you have an account on Ticket System. © {{Year}}".

  **Why:** the single editable design every email uses (FR-123, research R24). It lives next to `EmailService`, the only code that uses it. It is server-side HTML, so the front-end no-px rule does not apply.
- [X] T032 [US2] In `API/API.csproj`, add `<ItemGroup><EmbeddedResource Include="Services\Email\Templates\card.html" LogicalName="EmailTemplates.card.html" /></ItemGroup>`. **Why:** compiles the template into the DLL, so it is always found whatever folder the app runs from. Reading it from disk could fail in production (research R24).
- [X] T033 [P] [US2] Create `API/Helpers/Email/EmailTemplate.cs`, containing `public record EmailCard(string Title, string Greeting, string Message, string? Quote, IReadOnlyList<KeyValuePair<string, string>> Summary, string ButtonText, string ButtonUrl, string? Note)` and `public static class EmailTemplate` with:
  - `RenderHtml(EmailCard card)`: loads `EmailTemplates.card.html` once via `typeof(EmailTemplate).Assembly.GetManifestResourceStream`, cached in a `static readonly Lazy<string>`. It replaces every token with `WebUtility.HtmlEncode` values; `Quote` becomes an encoded, styled block with `\n` turned into `<br>`, or `""`; `Summary` becomes encoded table rows, or `""`; `{{Year}}` is the current year.
  - `RenderText(EmailCard card)`: the plain-text version (title, greeting, message, quote, summary lines, "ButtonText: url", note).

  **Why:** fills the template safely. Everything user-typed is encoded, so a name like `<script>` stays text (FR-124). It is static and DB-free, so it belongs in `Helpers/`.
- [X] T034 [P] [US2] Create `API/Helpers/Email/TicketEmailRecipients.cs` with `public enum TicketEmailKind { TicketReceived, TicketAssigned, TicketStatusChanged, TicketReopened, TicketReopenConfirmation, TicketReply }` and `public static IReadOnlyList<(TicketEmailKind Kind, string RecipientId)> For(TicketEvent e)`. The rules, from data-model.md "Who is told about what":
  - `Created` → (TicketReceived, customer), (TicketAssigned, agent)
  - `StatusChanged` → (TicketStatusChanged, customer)
  - `Reopened` → (TicketReopened, agent), (TicketReopenConfirmation, customer)
  - `Commented` by Agent/Admin → (TicketReply, customer); by the customer → none
  - `Assigned` → (TicketAssigned, new agent)
  - `PriorityChanged` → none

  Then remove any entry whose recipient is the actor, except TicketReceived and TicketReopenConfirmation. **Why:** "who gets which email" in one readable, DB-free table (FR-120–FR-122, clarification 2).
- [X] T035 [US2] Rewrite `API/Services/Email/EmailService.cs`:
  - `SendLinkEmailAsync` builds an `EmailCard` (no summary) and sends `EmailTemplate.RenderText`/`RenderHtml`. The three account emails keep their subjects and texts.
  - Add `public Task SendTicketEmailAsync(TicketEmailKind kind, User recipient, Ticket ticket, string categoryName, string actorName, string? text)`. It builds subject, title, message, quote and button per [contracts/emails.md](contracts/emails.md):
    - status-specific messages for In Progress, Resolved and Closed;
    - comment preview cut to 300 chars + "…";
    - summary rows Title / Status (In Progress, Re-opened labels) / Priority / Category;
    - link `{ClientBaseUrl}/tickets/{ticket.Id}`.
  - Send through the existing `TrySendAsync`, using the kind name as `emailType`.

  **Why:** every email now shares the card design (FR-123), and the ticket emails exist (FR-120, FR-121). Failures are still logged and swallowed (FR-125).
- [X] T036 [US2] In `API/Services/Tickets/TicketEventPublisher.cs`, inject `MongoDbContext db` and `EmailService emailService`. In `PublishAsync`:
  1. get the recipients from `TicketEmailRecipients.For(e)`; if there are none, skip;
  2. load those users with one `Find(In(Id, ids))` query, projecting only `Id`, `Name`, `Email`, `Role` (never password or token hashes);
  3. load the category name (deleted categories included);
  4. call `SendTicketEmailAsync` for each recipient, one after another, inside `RunSafelyAsync("email", ...)`.

  **Why:** sends the right emails after every ticket change, without `TicketService` knowing about emails (research R25).

**Checkpoint**: quickstart S2 passes. Account emails (register, forgot password, invite) show the new card.

---

## Phase 5: User Story 3 — Image attachments on tickets and comments (Priority: P2)

**Goal**: JPG/PNG images (≤ 5 files, ≤ 5 MB each, checked by content) on new tickets, comments and re-open reasons, stored in Cloudinary and visible only to people who can see the ticket.

**Independent Test**: [quickstart.md](quickstart.md) S3, plus the image step of S1.

### Back end

- [ ] T037 [P] [US3] Create `API/Services/Settings/CloudinaryOptions.cs`: `public class CloudinaryOptions { public const string SectionName = "Cloudinary"; public string CloudName … ApiKey … ApiSecret … }` (all `= string.Empty`), commented like `SmtpOptions`. **Why:** typed settings filled from configuration and user secrets (options pattern, like `SmtpOptions`). It stays in `Services/Settings/` because we avoid an `Options` namespace.
- [ ] T038 [P] [US3] Create `API/Models/Entities/Attachment.cs` with fields from data-model.md:
  - `PublicId` (string)
  - `FileName` (string, "original name, trimmed, max 255 chars")
  - `ContentType` (string, "`image/jpeg` or `image/png`, decided from the file's bytes")
  - `SizeBytes` (long, "1 … 5,242,880")
  - `Width`, `Height` (int)
  - `UploadedById` (string, `[BsonRepresentation(BsonType.ObjectId)]`)
  - `UploadedAt` (DateTime UTC)

  No `[BsonId]`, because it is embedded. **Why:** the image info stored inside a ticket or comment. It has no collection of its own, since it is never queried alone. The URL is not stored; it is signed per response (research R21).
- [ ] T039 [US3] Add `public List<Attachment> Attachments { get; set; } = [];` to `API/Models/Entities/Ticket.cs` with the comment "0–5 description images". **Why:** description images belong to the ticket document (FR-110).
- [ ] T040 [US3] Add `public List<Attachment> Attachments { get; set; } = [];` to `API/Models/Entities/Comment.cs` with the comment "0–5 images". **Why:** comment and re-open images belong to their comment (FR-110).
- [ ] T041 [P] [US3] Create `API/DTOs/Attachments/AttachmentDto.cs`: `public record AttachmentDto(string FileName, string ContentType, long SizeBytes, int Width, int Height, string Url, string ThumbnailUrl);`. **Why:** the response shape from contracts/rest-api.md. It holds signed URLs and never the Cloudinary public id or secret.
- [ ] T042 [US3] Add `IReadOnlyList<AttachmentDto> Attachments` after `Description` in `API/DTOs/Tickets/TicketDetailDto.cs`. **Why:** the detail page shows description images (contract).
- [ ] T043 [US3] Add `IReadOnlyList<AttachmentDto> Attachments` after `IsReopenReason` in `API/DTOs/Comments/CommentDto.cs`. **Why:** the conversation shows comment images (contract).
- [ ] T044 [US3] In `API/DTOs/Comments/AddCommentRequest.cs`, change to `public record AddCommentRequest([StringLength(5000, ErrorMessage = "Messages can be up to 5,000 characters.")] string? Body);`. The comment should say it arrives as form fields and that "text or at least one image" is checked in `TicketService`. **Why:** the body may be empty when images are attached (FR-115, data-model.md "0–5,000 chars when at least one image is attached").
- [ ] T045 [P] [US3] Create `API/Helpers/Attachments/ImageFileRules.cs`, a static class with:
  - `MaxFiles = 5` and `MaxBytes = 5 * 1024 * 1024`;
  - `public static string? DetectContentType(ReadOnlySpan<byte> header)`, returning `"image/jpeg"` for `FF D8 FF`, `"image/png"` for `89 50 4E 47 0D 0A 1A 0A`, else null;
  - `public static async Task<IReadOnlyList<string>> ValidateAsync(IReadOnlyList<IFormFile> files)`, which checks count first ("You can attach up to 5 images."), then each file: size 0 → "{name} is empty.", > MaxBytes → "{name} is larger than 5 MB.", and the first 8 bytes read through `OpenReadStream` → "{name} is not allowed. Only JPG and PNG images can be attached." (`name` = `Path.GetFileName(file.FileName)`).

  **Why:** the server-side upload checks for count, size and real type, done before anything is stored (constitution II, FR-111–FR-113, research R22). It never trusts the extension or the browser's Content-Type.
- [ ] T046 [P] [US3] Create `API/Services/Attachments/IImageStorage.cs`, containing `public record StoredImage(string PublicId, int Width, int Height);` and an interface with:
  - `Task<StoredImage> UploadAsync(Stream content, string folder, CancellationToken ct)`
  - `Task DeleteAsync(string publicId)`
  - `string GetUrl(string publicId)`
  - `string GetThumbnailUrl(string publicId)`

  **Why:** like `IEmailSender`, the app depends on "something that stores images", not on Cloudinary itself, so the provider can be swapped in `Program.cs`.
- [ ] T047 [US3] Create `API/Services/Attachments/CloudinaryImageStorage.cs`, implementing `IImageStorage` with a `Cloudinary` client built from `IOptions<CloudinaryOptions>` (`new Account(CloudName, ApiKey, ApiSecret)`, `Api.Secure = true`):
  - **Upload**: `ImageUploadParams { File = new FileDescription(Guid.NewGuid().ToString("N"), stream), Folder = folder, Type = "authenticated", UniqueFilename = true, Overwrite = false }`, via `UploadAsync`. Throw `InvalidOperationException` when `result.Error != null`.
  - **Delete**: `DestroyAsync(new DeletionParams(publicId) { Type = "authenticated", ResourceType = ResourceType.Image })`.
  - **URLs**: `cloudinary.Api.UrlImgUp.Type("authenticated").Signed(true).Secure(true)`, with `.Transform(new Transformation().Width(320).Height(240).Crop("fill"))` for thumbnails, then `.BuildUrl(publicId)`.

  **Why:** stores images privately on Cloudinary. Only signed URLs work, and the API hands them out only to users who can see the ticket (FR-114, research R21). The secret never leaves the server.
- [ ] T048 [P] [US3] Add these to `API/Services/Common/AppException.cs`:
  - `UploadFailed()` → 503 `upload_failed`, "We could not store your images. Nothing was saved. Please try again."
  - `RequestTooLarge()` → 413 `request_too_large`, "The upload is too large. Attach up to 5 images of at most 5 MB each."
  - `ImagesInvalid(IReadOnlyList<string> messages)` → 400 `validation_failed`, with message = first message and `errors = { images: messages }`

  **Why:** the documented error codes from contracts/rest-api.md, built in one place.
- [ ] T049 [US3] Create `API/Services/Attachments/AttachmentService.cs` (primary constructor `IImageStorage storage, TimeProvider time, ILogger<AttachmentService> logger`) with:
  - `public async Task<List<Attachment>> SaveAsync(IReadOnlyList<IFormFile> files, string folder, string uploaderId, CancellationToken ct)`:
    1. return `[]` if there are no files;
    2. run `ImageFileRules.ValidateAsync`, and throw `ImagesInvalid` if there are any messages;
    3. upload one file at a time, building `Attachment` objects with the detected content type, trimmed file name (max 255) and size;
    4. if any upload throws, log it, call `DeleteAsync` on the ones already uploaded, and throw `AppException.UploadFailed()`.
  - `public async Task DeleteAsync(IEnumerable<Attachment> attachments)`: best effort, logging each failure with the public id only.

  **Why:** "all images stored, or none" (FR-116, research R21). It is a service because it calls external storage.
- [ ] T050 [US3] In `API/Helpers/Tickets/TicketMapper.cs`, add an `IImageStorage storage` parameter to `ToDetail` and `ToComment`, and a private `ToAttachment(Attachment a, IImageStorage storage)` that builds `AttachmentDto` with `storage.GetUrl`/`GetThumbnailUrl`. Map `ticket.Attachments` and `comment.Attachments`. **Why:** signed URLs are created only when building a response for someone who already passed the ticket's view check (FR-114). Signing is pure computation, with no network call, so the mapper stays DB-free.
- [ ] T051 [US3] In `API/Services/Tickets/TicketService.cs`, inject `AttachmentService attachments` and `IImageStorage storage`, and pass `storage` to every `TicketMapper` call. Then:
  - **`CreateAsync`**: add a parameter `IReadOnlyList<IFormFile> images`. After the category check, set `var ticketId = ObjectId.GenerateNewId().ToString();`, run `SaveAsync(images, $"tickets/{ticketId}", user.UserId, ct)`, and set `Id = ticketId, Attachments = saved` on the new ticket. Wrap `InsertOneAsync` in try/catch: on failure, `await attachments.DeleteAsync(saved)` and rethrow.
  - **`AddCommentAsync`**: add `images`. If `string.IsNullOrWhiteSpace(request.Body) && images.Count == 0`, throw `Validation("body", "Write a message or attach an image.")`. Save the images to `tickets/{ticket.Id}`. Set `Body = request.Body?.Trim() ?? ""` and `Attachments`. Delete the images if the insert fails.
  - **`ReopenAsync`**: add `images` and save them onto the reason comment. Also delete them when the insert fails or the conditional update loses the race.

  **Why:** attaches images to the three posts while keeping each post all-or-nothing (FR-110, FR-115, FR-116). The ticket id is generated first so the Cloudinary folder is known before the ticket exists (research R21).
- [ ] T052 [US3] In `API/Controllers/TicketsController.cs`, change `Create`, `AddComment` and `Reopen` to take `[FromForm] … request, [FromForm] List<IFormFile> images` (an empty list when no files are sent) and pass `images` to the service. On those three actions add:
  - `[Consumes("multipart/form-data")]`
  - `[RequestSizeLimit(30 * 1024 * 1024)]`
  - `[RequestFormLimits(MultipartBodyLengthLimit = 30 * 1024 * 1024)]`

  Comment: like `multer` in Express; 30 MB = 5 × 5 MB + text. **Why:** the multipart contract from contracts/rest-api.md. The size limit cuts off oversized uploads before they are read into memory (research R22, R23).
- [ ] T053 [US3] In `API/Controllers/Infrastructure/ApiExceptionHandler.cs`, add a branch before the generic one: `exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }` → use `AppException.RequestTooLarge()`'s status, code and message, and log a warning. **Why:** without it, a too-big upload would surface as a 500 "Something went wrong" instead of the documented `413 request_too_large`.
- [ ] T054 [US3] In `API/Program.cs`:
  - add `builder.Services.Configure<CloudinaryOptions>(builder.Configuration.GetSection(CloudinaryOptions.SectionName));`
  - add `builder.Services.AddSingleton<IImageStorage, CloudinaryImageStorage>();` (one Cloudinary client, thread-safe, like `MongoClient`)
  - add `builder.Services.AddScoped<AttachmentService>();`
  - add the `using`s

  **Why:** registers the new settings and services so controllers and services can receive them.

### Front end

- [ ] T055 [P] [US3] In `client/src/api/tickets.js`, `createTicket({ title, description, categoryId, priority, images = [] })` and `addComment(ticketId, { body, images = [] })` now build `FormData` (each file appended as `images`). Update the calling code in later tasks. Do not set `Content-Type` by hand; axios adds the multipart boundary.
- [ ] T056 [P] [US3] Create `client/src/components/ui/ImagePicker.jsx`, a controlled component (`value` is a file array, plus `onChange` and `error`). It has:
  - a "Add images" button (≥ 2.75rem tall) that opens a hidden `<input type="file" accept="image/jpeg,image/png" multiple>`;
  - drag-and-drop on wider screens;
  - thumbnails from `URL.createObjectURL`, revoked on remove/unmount, each with a remove button;
  - the hint "JPG or PNG, up to 5 images, 5 MB each";
  - immediate validation with `validateImages` from `utils/validation.js`: rejected files are not added, and their messages are shown under the picker.

  Use rem/Tailwind only.
- [ ] T057 [P] [US3] Create `client/src/components/ui/ImageGallery.jsx`. It renders `attachments` as a responsive grid of `thumbnailUrl` buttons (`alt` = file name, width/height from the DTO to avoid layout jumps). Clicking one opens the existing `Modal` with the full `url` image, scaled to fit the screen. It renders nothing for an empty list.
- [ ] T058 [US3] In `client/src/features/tickets/NewTicketPage.jsx`, add an `ImagePicker` under Description (react-hook-form `Controller` or `useState`) labelled "Screenshots (optional)", and send `images` with `createTicket`. Show `errors.images` from the server under the picker. Show `upload_failed` and `request_too_large` messages in the form.
- [ ] T059 [US3] In `client/src/features/tickets/components/CommentForm.jsx`, add an `ImagePicker`. The body is valid when it has text **or** images are chosen (`commentRules(hasImages)`). Send `{ body, images }` and clear both after success.
- [ ] T060 [US3] In `client/src/features/tickets/components/ReopenDialog.jsx`, add an optional `ImagePicker` ("Add screenshots (optional)") and send its files with `reopenTicket`.
- [ ] T061 [US3] In `client/src/features/tickets/components/Conversation.jsx`, render `<ImageGallery attachments={c.attachments} />` under each comment's text, and render the text paragraph only when `c.body` is not empty.
- [ ] T062 [US3] In `client/src/features/tickets/TicketDetailPage.jsx`, render `<ImageGallery attachments={ticket.attachments} />` inside the description section, under the text.

**Checkpoint**: quickstart S3 and S1 step 4 pass. In the Cloudinary console, assets are of type **authenticated**.

---

## Phase 6: User Story 4 — Live notification bell and live conversation (Priority: P2)

**Goal**: stored notifications with a live bell, and open ticket pages that update when someone else changes the ticket.

**Independent Test**: [quickstart.md](quickstart.md) S4.

### Back end

- [X] T063 [P] [US4] Create `API/Models/Enums/NotificationType.cs`: `public enum NotificationType { Commented, StatusChanged, Reopened, Assigned }`. **Why:** the kinds of bell messages (data-model.md). They are stored as text in MongoDB.
- [X] T064 [P] [US4] Create `API/Models/Entities/Notification.cs` with fields from data-model.md:
  - `Id` (`[BsonId]`, ObjectId)
  - `RecipientId`, `TicketId`, `ActorId` (ObjectId strings)
  - `TicketTitle`, `Message`, `ActorName`
  - `Type` (`NotificationType`)
  - `IsRead` (bool, "default `false`")
  - `CreatedAt` (DateTime UTC)

  **Why:** one document per recipient per event, so the bell needs no joins and survives being offline (FR-130, research R20).
- [X] T065 [US4] Add `public IMongoCollection<Notification> Notifications { get; }` to `API/Data/MongoDbContext.cs`, set to `database.GetCollection<Notification>("notifications")`. **Why:** the context is the one place that knows collection names.
- [X] T066 [US4] In `API/Data/DatabaseInitializer.cs`, create these indexes on `db.Notifications`:
  - `{ recipientId: 1, createdAt: -1 }`, with the comment "bell list, newest first"
  - `{ recipientId: 1, isRead: 1 }`, with the comment "unread count / mark all read"

  **Why:** indexes are defined in code, in `Data/` (constitution stack rules), and match the two read patterns in data-model.md.
- [X] T067 [P] [US4] Create `API/DTOs/Notifications/NotificationDto.cs`: `public record NotificationDto(string Id, string TicketId, string TicketTitle, NotificationType Type, string Message, string ActorName, bool IsRead, DateTime CreatedAt);`. **Why:** the shape shared by `GET /notifications` and the hub's `notificationCreated` event (contracts).
- [X] T068 [P] [US4] Create `API/DTOs/Notifications/NotificationPageDto.cs`: `public record NotificationPageDto(IReadOnlyList<NotificationDto> Items, int Page, int PageSize, long TotalCount, long UnreadCount);`. **Why:** the paged list plus unread count from contracts/rest-api.md, in one response.
- [X] T069 [P] [US4] Create `API/DTOs/Notifications/UnreadCountDto.cs`: `public record UnreadCountDto(long UnreadCount);`. **Why:** the response of unread-count, read and read-all (contract).
- [X] T070 [P] [US4] Create `API/Helpers/Notifications/NotificationRecipients.cs`: `public static (string RecipientId, NotificationType Type, string Message)? For(TicketEvent e)`. Every event tells at most one person, so it returns one recipient or `null`. The rules:
  - `Created` / `Assigned` → agent, Assigned, "A ticket was assigned to you"
  - `Commented` by the customer → agent, "{actor} commented on a ticket"; by an agent/admin → customer, "{actor} replied to your ticket"
  - `StatusChanged` → customer, "Status changed to {label}" (In Progress / Resolved / Closed)
  - `Reopened` → agent, "{actor} re-opened a ticket"
  - `PriorityChanged` → none

  Return `null` when the recipient is the actor. Admins are never picked unless they are the assigned agent (clarification 3). **Why:** "who gets which bell message" in one DB-free table (FR-130, FR-131).
- [X] T071 [US4] In `API/Services/Tickets/TicketService.cs`, add `public async Task<bool> CanViewAsync(CurrentUserInfo user, string ticketId, CancellationToken ct = default)`, which returns `false` for an invalid id. Otherwise it counts documents matching `Id == ticketId` AND `TicketRules.VisibilityFilter(user)` (`.AnyAsync`). **Why:** the hub needs the same visibility rule as the REST API before letting a connection listen to a ticket (FR-135, FR-136). The rule stays in the service.
- [X] T072 [US4] Create `API/Controllers/Hubs/NotificationHub.cs`: `[Authorize] public class NotificationHub(TicketService ticketService) : Hub` with:
  - `public static string TicketGroup(string ticketId) => $"ticket:{ticketId}";`
  - `public async Task<bool> JoinTicket(string ticketId)`: if `await ticketService.CanViewAsync(Context.User!.ToCurrentUser(), ticketId)`, call `Groups.AddToGroupAsync(Context.ConnectionId, TicketGroup(ticketId))` and return true; else return false
  - `public Task LeaveTicket(string ticketId)` → `RemoveFromGroupAsync`

  Comments: explain hubs (a long-lived connection where both sides call methods, like socket.io rooms) and that `Clients.User(id)` uses the `NameIdentifier` claim set at sign-in. **Why:** the live channel from contracts/realtime-hub.md. It is part of the thin HTTP layer, so it lives under `Controllers/` and calls a service for its one rule.
- [X] T073 [US4] Create `API/Services/Notifications/NotificationService.cs` (primary constructor `MongoDbContext db, IHubContext<NotificationHub> hub, TimeProvider time, ILogger<NotificationService> logger`) with:
  - `CreateAsync(TicketEvent e, string recipientId, NotificationType type, string message)`: insert one notification with `InsertOneAsync` (`TicketTitle` = ticket title, `ActorName` = `e.Actor.Name`), then count the recipient's unread and `hub.Clients.User(recipientId).SendAsync("notificationCreated", new { notification = dto, unreadCount })`. A failed push is logged, never thrown.
  - `ListAsync(string userId, int page, int pageSize, CancellationToken ct)`: newest first, `pageSize` clamped 1–100 → `NotificationPageDto`.
  - `GetUnreadCountAsync(userId, ct)`.
  - `MarkReadAsync(userId, id, ct)`: filter `Id == id && RecipientId == userId`; no match → `AppException.NotFound()`.
  - `MarkAllReadAsync(userId, ct)`.

  Both mark methods push `unreadCountChanged` `{ unreadCount }` to the user and return `UnreadCountDto`. Include a private `ToDto`. **Why:** saves first, then pushes, so nothing is lost when a user is offline or a push fails (research R20). Every query filters by the caller's id, so users only ever touch their own notifications (constitution II).
- [X] T074 [US4] Create `API/Controllers/NotificationsController.cs`: `[ApiController] [Route("api/v1/notifications")]` with:
  - `GET ""` (`[FromQuery, Range(1, int.MaxValue)] int page = 1`, `[FromQuery, Range(1, 100)] int pageSize = 20`)
  - `GET "unread-count"`
  - `POST "{id}/read"`
  - `POST "read-all"`

  Each passes `User.ToCurrentUser().UserId` to `NotificationService`. **Why:** the REST endpoints from contracts/rest-api.md. It is thin, like the other controllers.
- [X] T075 [US4] In `API/Services/Tickets/TicketEventPublisher.cs`, inject `NotificationService notifications` and `IHubContext<NotificationHub> hub`. In `PublishAsync`, before emails:
  1. if `NotificationRecipients.For(e)` returns someone, `RunSafelyAsync("notification", ...)` calls `CreateAsync` for them;
  2. `RunSafelyAsync("ticket push", ...)`: `hub.Clients.Group(NotificationHub.TicketGroup(e.Ticket.Id)).SendAsync("ticketChanged", new { ticketId = e.Ticket.Id, kind = e.Kind.ToString() })`, skipped for `Created`, which nobody is viewing yet.

  **Why:** bells and open ticket pages update within seconds of every change (FR-132, FR-135). Failures never fail the action.
- [X] T076 [US4] In `API/Program.cs`:
  - add `builder.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));`
  - add `builder.Services.AddScoped<NotificationService>();`
  - after `app.MapControllers();`, add `app.MapHub<NotificationHub>("/hubs/notifications");`
  - add the `using`s, with a comment explaining the hub endpoint and that the fallback policy plus `[Authorize]` keep it signed-in only

  **Why:** turns SignalR on (it's built into ASP.NET Core) and exposes the hub URL from contracts/realtime-hub.md. Enums are sent as text, as in the REST API.

### Front end

- [X] T077 [P] [US4] Create `client/src/api/notifications.js` with `listNotifications({ page, pageSize })`, `getUnreadCount()`, `markRead(id)` and `markAllRead()`, all returning `r.data`.
- [X] T078 [P] [US4] Add `formatRelative(value)` to `client/src/utils/format.js`, using `Intl.RelativeTimeFormat` ("just now", "5 minutes ago", "yesterday", or a date after 7 days).
- [X] T079 [US4] Create `client/src/realtime/RealtimeProvider.jsx`. When `user` (from `useAuth`) is set, it builds `new HubConnectionBuilder().withUrl('/hubs/notifications').withAutomaticReconnect().build()` and starts it, then stops it on sign-out or unmount. It exposes, through a `RealtimeContext`:
  - `subscribe(event, handler)`, which returns an unsubscribe function;
  - `joinTicket(id)` and `leaveTicket(id)`, which are safe to call before the connection starts (queue until connected);
  - a `reconnectedAt` timestamp, updated in `onreconnected`, so consumers can refresh.

  On reconnect it re-joins the tickets that were joined (FR-137).
- [X] T080 [US4] Create `client/src/realtime/useRealtime.js`, which exports `RealtimeContext` and `useRealtime()` (the same pattern as `auth/useAuth.js`, so Fast Refresh lint rules pass).
- [X] T081 [US4] Wrap the app in `RealtimeProvider` inside `AuthProvider` where the providers are rendered (`client/src/main.jsx` or `client/src/App.jsx`, whichever renders `AuthProvider`).
- [X] T082 [US4] Create `client/src/features/notifications/NotificationBell.jsx`:
  - a bell icon button (`aria-label` "Notifications, N unread", ≥ 2.75rem) with a red count badge, shown as "9+" above 9;
  - it loads `getUnreadCount()` on mount and on `reconnectedAt` change, and subscribes to `notificationCreated` (prepend to the list and set the count) and `unreadCountChanged`;
  - clicking opens a dropdown (full-width sheet on phones) that loads `listNotifications({ pageSize: 20 })`;
  - each item shows message, ticket title and `formatRelative(createdAt)`, unread items get a tinted background and a dot, and clicking one calls `markRead`, closes the dropdown and navigates to `/tickets/{ticketId}`;
  - it has a "Mark all as read" button, a "See all" link to `/notifications`, and the empty state "You're all caught up.";
  - it closes on outside click or Escape.
- [X] T083 [US4] Create `client/src/features/notifications/NotificationsPage.jsx` at `/notifications`: a paged list using the existing `Pagination`, with the same item look, "Mark all as read", and an empty state.
- [X] T084 [US4] In `client/src/routes.jsx`, add the `/notifications` route inside the signed-in `Layout`, for all three roles.
- [X] T085 [US4] In `client/src/components/Layout.jsx`, put `<NotificationBell />` in the top bar next to `UserBadge`, in a flex group so phones show menu, bell and avatar.
- [X] T086 [US4] Create `client/src/features/tickets/hooks/useTicketLive.js`: `useTicketLive(ticketId, onChange)`. It calls `joinTicket(ticketId)` on mount and on id change, and `leaveTicket` on cleanup. It subscribes to `ticketChanged`, calling `onChange()` when `ticketId` matches, and also calls `onChange()` when `reconnectedAt` changes.
- [X] T087 [US4] In `client/src/features/tickets/TicketDetailPage.jsx`, call `useTicketLive(id, reload)`. Make sure a reload that ends in 404 (the ticket was reassigned away) shows `NotFoundPage`, which the existing `error?.status === 404` branch already does, and that a live reload does not show the skeleton (the existing `loading && !ticket` keeps the old ticket on screen).

**Checkpoint**: quickstart S4 passes (two browsers).

---

## Phase 7: User Story 5 — Clearer forms, better register page, better conversation (Priority: P3)

**Goal**: descriptive validation everywhere, a polished register page, a conversation that only appears when there are comments and is easier to read, and role-based comment-box titles.

**Independent Test**: [quickstart.md](quickstart.md) S5.

- [ ] T088 [P] [US5] Create `client/src/components/ui/FormErrorSummary.jsx`. It shows a red rounded box (`role="alert"`) listing messages that belong to no field, rendering nothing when empty. Use it for the leftover messages returned by `applyServerErrors` (FR-141).
- [ ] T089 [P] [US5] Create `client/src/components/ui/PasswordChecklist.jsx`. It takes `password` and shows three live rows ("At least 8 characters", "Contains a letter", "Contains a number"), each with a check or a dot icon and `aria-live="polite"`.
- [ ] T090 [US5] Redesign `client/src/features/auth/RegisterPage.jsx` (FR-142):
  - keep `AuthCard`, with the subtitle "Create an account to submit and track support tickets.";
  - fields grouped with hints: Name ("As you'd like agents to address you"), Email ("We'll send a verification link here"), Password (`PasswordInput`, which already has a show/hide toggle, plus `PasswordChecklist` under it), Confirm password;
  - all rules from `utils/validation.js`, with `useForm({ mode: 'onTouched' })`;
  - server errors via `applyServerErrors` + `FormErrorSummary`, keeping the existing `email_taken` reset link;
  - a full-width primary button "Create account" with a loading state, and "Already have an account? Sign in";
  - check the layout at 20rem width.

  Update the "Check your email" state to the same polish.
- [ ] T091 [P] [US5] In `client/src/features/auth/LoginPage.jsx`, use `emailRules`, a `required` password message "Password is required.", `mode: 'onTouched'` and `FormErrorSummary` for non-field errors such as `invalid_credentials`.
- [ ] T092 [P] [US5] In `client/src/features/auth/ForgotPasswordPage.jsx`, use `emailRules`, `mode: 'onTouched'` and `FormErrorSummary`.
- [ ] T093 [P] [US5] In `client/src/features/auth/ResetPasswordPage.jsx`, use `passwordRules`, `confirmPasswordRules`, `PasswordChecklist`, `mode: 'onTouched'` and `FormErrorSummary`.
- [ ] T094 [P] [US5] In `client/src/features/admin/components/UserFormModal.jsx`, use `nameRules`/`emailRules`, give the role and category fields specific messages ("Choose a role.", "Agents need at least one category."), and use `mode: 'onTouched'`, `applyServerErrors` and `FormErrorSummary`.
- [ ] T095 [P] [US5] In `client/src/features/admin/components/CategoryFormModal.jsx`, use `categoryNameRules`, give the default agent the message "Choose the default agent for this category.", and use `mode: 'onTouched'`, `applyServerErrors` and `FormErrorSummary`.
- [ ] T096 [US5] In `client/src/features/tickets/NewTicketPage.jsx`, use `titleRules`, `descriptionRules` and `categoryRules`, `mode: 'onTouched'`, add a hint under Description ("Include what you expected, what happened, and any error messages"), and use `applyServerErrors` + `FormErrorSummary` in place of the manual loop.
- [ ] T097 [US5] In `client/src/features/tickets/components/CommentForm.jsx`, take the title from `useAuth().user.role`: "Add a comment" (Customer) or "Reply to customer" (Agent/Admin). Set the button to "Post comment" / "Send reply", add placeholder text, use `mode: 'onTouched'` and `applyServerErrors` + `FormErrorSummary`. Update the top comment (FR-145).
- [ ] T098 [US5] In `client/src/features/tickets/components/ReopenDialog.jsx`, use `FormErrorSummary` for leftover server messages.
- [ ] T099 [US5] Redesign `client/src/features/tickets/components/Conversation.jsx` (FR-144):
  - a new prop `currentUserId`;
  - a heading "Conversation" with the comment count;
  - chat-style rows: an initials avatar, then a bubble with author name, a role badge for **every** role (Customer / Agent / Admin, colors as in `Layout`'s `roleBadge`), and `formatDateTime`;
  - the viewer's own messages aligned right with an indigo tint, others left in white (on phones both full width, with a "You" label instead of right alignment);
  - re-open reasons get an amber "Re-open reason" label and an amber left border;
  - text keeps line breaks (`whitespace-pre-wrap`), with images via `ImageGallery`;
  - remove the "No replies yet." branch.
- [ ] T100 [US5] In `client/src/features/tickets/TicketDetailPage.jsx`, render `<Conversation comments={ticket.comments} currentUserId={user.id} />` only when `ticket.comments.length > 0` (FR-143). Check the `user` object's id field name in `auth/AuthContext.jsx` / the `/auth/me` response.

**Checkpoint**: quickstart S5 passes.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [ ] T101 [P] Add a note under the title of `specs/001-support-ticket-system/spec.md`: "FR-008, FR-015, FR-018, FR-021–FR-023 and FR-028 are changed by `specs/002-reopen-notifications-attachments/spec.md`." Purpose: readers of 001 find the newer rules.
- [ ] T102 Run `dotnet build` in `API/`: no errors, no new warnings (constitution merge gate).
- [ ] T103 Run `npm run lint` (includes the no-px check) and `npm run build` in `client/`: both pass.
- [ ] T104 Walk through [quickstart.md](quickstart.md) S1–S6 end to end with two browsers and real mailboxes, and fix anything that fails.

---

## Dependencies & Execution Order

### Phase dependencies

- **Setup (Phase 1)** → **Foundational (Phase 2)** → user stories → **Polish (Phase 8)**.
- **US1 (P1)**: needs Phase 2 only.
- **US2 (P1)**: needs Phase 2. It reads `TicketStatus.Reopened`/`TicketEventKind.Reopened` labels, so do it **after US1** (T010) to avoid editing labels twice.
- **US3 (P2)**: needs US1 (T021 `ReopenAsync`, T029 `ReopenDialog`), because it adds images to the re-open flow.
- **US4 (P2)**: needs Phase 2. It is independent of US2 and US3, and can run in parallel with them by another developer. It edits the same publisher as US2 (T036 vs T075), so merge carefully.
- **US5 (P3)**: needs US1 (ReopenDialog) and US3 (ImageGallery in Conversation) for T098–T100. T088–T095 can start any time after Phase 2.

### Within a story

Enums/entities → DTOs → helpers → services → controllers → `Program.cs` → front end. .NET tasks are done **one at a time** (Principle V); `[P]` only means "no dependency", not "do at once".

### Files touched by several tasks (always in ID order)

- `API/Services/Tickets/TicketService.cs`: T008, T021, T051, T071
- `API/Services/Tickets/TicketEventPublisher.cs`: T006, T036, T075
- `API/Program.cs`: T007, T054, T076
- `API/Controllers/TicketsController.cs`: T022, T052
- `API/Helpers/Tickets/TicketMapper.cs`: T019, T050
- `client/src/features/tickets/TicketDetailPage.jsx`: T030, T062, T087, T100

## Parallel Examples

```text
# Phase 1, together:
T002 appsettings.json   T003 npm signalr   T004 vite proxy

# US1, models and DTOs, after T010:
T011 Ticket.cs   T012 Comment.cs   T013 CreateTicketRequest.cs   T014 ReopenTicketRequest.cs
T015 TicketPermissionsDto.cs   T016 TicketDetailDto.cs   T017 CommentDto.cs   T020 AppException.cs
# US1 front end, together:
T023 api   T024 StatusBadge   T025 TicketActions   T026 TicketList   T027 StatusBreakdown   T028 NewTicketPage

# US3 building blocks, together:
T037 CloudinaryOptions   T038 Attachment   T041 AttachmentDto   T045 ImageFileRules   T046 IImageStorage   T048 AppException
T055 api   T056 ImagePicker   T057 ImageGallery

# US4 building blocks, together:
T063 NotificationType   T064 Notification   T067–T069 DTOs   T070 NotificationRecipients   T077 api   T078 formatRelative

# US5 forms, together:
T088 FormErrorSummary   T089 PasswordChecklist   T091–T095 auth/admin forms
```

## Implementation Strategy

### MVP first

1. Phase 1 + Phase 2.
2. **US1**: re-open replaces follow-up. Stop, run quickstart S1, and demo. This alone fulfils "delete follow-up logic and add the new status".

### Incremental delivery

3. **US2** emails (S2), then demo.
4. **US3** images (S3), then demo.
5. **US4** live bell (S4), then demo.
6. **US5** front-end polish (S5).
7. Phase 8 gates, then merge.

Each story is usable on its own once its checkpoint passes; later stories only add to earlier ones.
