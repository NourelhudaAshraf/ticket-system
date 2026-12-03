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
- **[Story]**: US1 … US9 from [spec.md](spec.md)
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
  - `categoryNameRules`: "Category name is required (up to 60 characters)." (60, the API and data-model limit; corrected from 100 during US5)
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

- [X] T037 [P] [US3] Create `API/Services/Settings/CloudinaryOptions.cs`: `public class CloudinaryOptions { public const string SectionName = "Cloudinary"; public string CloudName … ApiKey … ApiSecret … }` (all `= string.Empty`), commented like `SmtpOptions`. **Why:** typed settings filled from configuration and user secrets (options pattern, like `SmtpOptions`). It stays in `Services/Settings/` because we avoid an `Options` namespace.
- [X] T038 [P] [US3] Create `API/Models/Entities/Attachment.cs` with fields from data-model.md:
  - `PublicId` (string)
  - `FileName` (string, "original name, trimmed, max 255 chars")
  - `ContentType` (string, "`image/jpeg` or `image/png`, decided from the file's bytes")
  - `SizeBytes` (long, "1 … 5,242,880")
  - `Width`, `Height` (int)
  - `UploadedById` (string, `[BsonRepresentation(BsonType.ObjectId)]`)
  - `UploadedAt` (DateTime UTC)

  No `[BsonId]`, because it is embedded. **Why:** the image info stored inside a ticket or comment. It has no collection of its own, since it is never queried alone. The URL is not stored; it is signed per response (research R21).
- [X] T039 [US3] Add `public List<Attachment> Attachments { get; set; } = [];` to `API/Models/Entities/Ticket.cs` with the comment "0–5 description images". **Why:** description images belong to the ticket document (FR-110).
- [X] T040 [US3] Add `public List<Attachment> Attachments { get; set; } = [];` to `API/Models/Entities/Comment.cs` with the comment "0–5 images". **Why:** comment and re-open images belong to their comment (FR-110).
- [X] T041 [P] [US3] Create `API/DTOs/Attachments/AttachmentDto.cs`: `public record AttachmentDto(string FileName, string ContentType, long SizeBytes, int Width, int Height, string Url, string ThumbnailUrl);`. **Why:** the response shape from contracts/rest-api.md. It holds signed URLs and never the Cloudinary public id or secret.
- [X] T042 [US3] Add `IReadOnlyList<AttachmentDto> Attachments` after `Description` in `API/DTOs/Tickets/TicketDetailDto.cs`. **Why:** the detail page shows description images (contract).
- [X] T043 [US3] Add `IReadOnlyList<AttachmentDto> Attachments` after `IsReopenReason` in `API/DTOs/Comments/CommentDto.cs`. **Why:** the conversation shows comment images (contract).
- [X] T044 [US3] In `API/DTOs/Comments/AddCommentRequest.cs`, change to `public record AddCommentRequest([StringLength(5000, ErrorMessage = "Messages can be up to 5,000 characters.")] string? Body);`. The comment should say it arrives as form fields and that "text or at least one image" is checked in `TicketService`. **Why:** the body may be empty when images are attached (FR-115, data-model.md "0–5,000 chars when at least one image is attached").
- [X] T045 [P] [US3] Create `API/Helpers/Attachments/ImageFileRules.cs`, a static class with:
  - `MaxFiles = 5` and `MaxBytes = 5 * 1024 * 1024`;
  - `public static string? DetectContentType(ReadOnlySpan<byte> header)`, returning `"image/jpeg"` for `FF D8 FF`, `"image/png"` for `89 50 4E 47 0D 0A 1A 0A`, else null;
  - `public static async Task<IReadOnlyList<string>> ValidateAsync(IReadOnlyList<IFormFile> files)`, which checks count first ("You can attach up to 5 images."), then each file: size 0 → "{name} is empty.", > MaxBytes → "{name} is larger than 5 MB.", and the first 8 bytes read through `OpenReadStream` → "{name} is not allowed. Only JPG and PNG images can be attached." (`name` = `Path.GetFileName(file.FileName)`).

  **Why:** the server-side upload checks for count, size and real type, done before anything is stored (constitution II, FR-111–FR-113, research R22). It never trusts the extension or the browser's Content-Type.
- [X] T046 [P] [US3] Create `API/Services/Attachments/IImageStorage.cs`, containing `public record StoredImage(string PublicId, int Width, int Height);` and an interface with:
  - `Task<StoredImage> UploadAsync(Stream content, string folder, CancellationToken ct)`
  - `Task DeleteAsync(string publicId)`
  - `string GetUrl(string publicId)`
  - `string GetThumbnailUrl(string publicId)`

  **Why:** like `IEmailSender`, the app depends on "something that stores images", not on Cloudinary itself, so the provider can be swapped in `Program.cs`.
- [X] T047 [US3] Create `API/Services/Attachments/CloudinaryImageStorage.cs`, implementing `IImageStorage` with a `Cloudinary` client built from `IOptions<CloudinaryOptions>` (`new Account(CloudName, ApiKey, ApiSecret)`, `Api.Secure = true`):
  - **Upload**: `ImageUploadParams { File = new FileDescription(Guid.NewGuid().ToString("N"), stream), Folder = folder, Type = "authenticated", UniqueFilename = true, Overwrite = false }`, via `UploadAsync`. Throw `InvalidOperationException` when `result.Error != null`.
  - **Delete**: `DestroyAsync(new DeletionParams(publicId) { Type = "authenticated", ResourceType = ResourceType.Image })`.
  - **URLs**: `cloudinary.Api.UrlImgUp.Type("authenticated").Signed(true).Secure(true)`, with `.Transform(new Transformation().Width(320).Height(240).Crop("fill"))` for thumbnails, then `.BuildUrl(publicId)`.

  **Why:** stores images privately on Cloudinary. Only signed URLs work, and the API hands them out only to users who can see the ticket (FR-114, research R21). The secret never leaves the server.
- [X] T048 [P] [US3] Add these to `API/Services/Common/AppException.cs`:
  - `UploadFailed()` → 503 `upload_failed`, "We could not store your images. Nothing was saved. Please try again."
  - `RequestTooLarge()` → 413 `request_too_large`, "The upload is too large. Attach up to 5 images of at most 5 MB each."
  - `ImagesInvalid(IReadOnlyList<string> messages)` → 400 `validation_failed`, with message = first message and `errors = { images: messages }`

  **Why:** the documented error codes from contracts/rest-api.md, built in one place.
- [X] T049 [US3] Create `API/Services/Attachments/AttachmentService.cs` (primary constructor `IImageStorage storage, TimeProvider time, ILogger<AttachmentService> logger`) with:
  - `public async Task<List<Attachment>> SaveAsync(IReadOnlyList<IFormFile> files, string folder, string uploaderId, CancellationToken ct)`:
    1. return `[]` if there are no files;
    2. run `ImageFileRules.ValidateAsync`, and throw `ImagesInvalid` if there are any messages;
    3. upload one file at a time, building `Attachment` objects with the detected content type, trimmed file name (max 255) and size;
    4. if any upload throws, log it, call `DeleteAsync` on the ones already uploaded, and throw `AppException.UploadFailed()`.
  - `public async Task DeleteAsync(IEnumerable<Attachment> attachments)`: best effort, logging each failure with the public id only.

  **Why:** "all images stored, or none" (FR-116, research R21). It is a service because it calls external storage.
- [X] T050 [US3] In `API/Helpers/Tickets/TicketMapper.cs`, add an `IImageStorage storage` parameter to `ToDetail` and `ToComment`, and a private `ToAttachment(Attachment a, IImageStorage storage)` that builds `AttachmentDto` with `storage.GetUrl`/`GetThumbnailUrl`. Map `ticket.Attachments` and `comment.Attachments`. **Why:** signed URLs are created only when building a response for someone who already passed the ticket's view check (FR-114). Signing is pure computation, with no network call, so the mapper stays DB-free.
- [X] T051 [US3] In `API/Services/Tickets/TicketService.cs`, inject `AttachmentService attachments` and `IImageStorage storage`, and pass `storage` to every `TicketMapper` call. Then:
  - **`CreateAsync`**: add a parameter `IReadOnlyList<IFormFile> images`. After the category check, set `var ticketId = ObjectId.GenerateNewId().ToString();`, run `SaveAsync(images, $"tickets/{ticketId}", user.UserId, ct)`, and set `Id = ticketId, Attachments = saved` on the new ticket. Wrap `InsertOneAsync` in try/catch: on failure, `await attachments.DeleteAsync(saved)` and rethrow.
  - **`AddCommentAsync`**: add `images`. If `string.IsNullOrWhiteSpace(request.Body) && images.Count == 0`, throw `Validation("body", "Write a message or attach an image.")`. Save the images to `tickets/{ticket.Id}`. Set `Body = request.Body?.Trim() ?? ""` and `Attachments`. Delete the images if the insert fails.
  - **`ReopenAsync`**: add `images` and save them onto the reason comment. Also delete them when the insert fails or the conditional update loses the race.

  **Why:** attaches images to the three posts while keeping each post all-or-nothing (FR-110, FR-115, FR-116). The ticket id is generated first so the Cloudinary folder is known before the ticket exists (research R21).
- [X] T052 [US3] In `API/Controllers/TicketsController.cs`, change `Create`, `AddComment` and `Reopen` to take `[FromForm] … request, [FromForm] List<IFormFile> images` (an empty list when no files are sent) and pass `images` to the service. On those three actions add:
  - `[Consumes("multipart/form-data")]`
  - `[RequestSizeLimit(30 * 1024 * 1024)]`
  - `[RequestFormLimits(MultipartBodyLengthLimit = 30 * 1024 * 1024)]`

  Comment: like `multer` in Express; 30 MB = 5 × 5 MB + text. **Why:** the multipart contract from contracts/rest-api.md. The size limit cuts off oversized uploads before they are read into memory (research R22, R23).
- [X] T053 [US3] In `API/Controllers/Infrastructure/ApiExceptionHandler.cs`, add a branch before the generic one: `exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }` → use `AppException.RequestTooLarge()`'s status, code and message, and log a warning. **Why:** without it, a too-big upload would surface as a 500 "Something went wrong" instead of the documented `413 request_too_large`.
- [X] T054 [US3] In `API/Program.cs`:
  - add `builder.Services.Configure<CloudinaryOptions>(builder.Configuration.GetSection(CloudinaryOptions.SectionName));`
  - add `builder.Services.AddSingleton<IImageStorage, CloudinaryImageStorage>();` (one Cloudinary client, thread-safe, like `MongoClient`)
  - add `builder.Services.AddScoped<AttachmentService>();`
  - add the `using`s

  **Why:** registers the new settings and services so controllers and services can receive them.

### Front end

- [X] T055 [P] [US3] In `client/src/api/tickets.js`, `createTicket({ title, description, categoryId, priority, images = [] })` and `addComment(ticketId, { body, images = [] })` now build `FormData` (each file appended as `images`). Update the calling code in later tasks. Do not set `Content-Type` by hand; axios adds the multipart boundary.
- [X] T056 [P] [US3] Create `client/src/components/ui/ImagePicker.jsx`, a controlled component (`value` is a file array, plus `onChange` and `error`). It has:
  - a "Add images" button (≥ 2.75rem tall) that opens a hidden `<input type="file" accept="image/jpeg,image/png" multiple>`;
  - drag-and-drop on wider screens;
  - thumbnails from `URL.createObjectURL`, revoked on remove/unmount, each with a remove button;
  - the hint "JPG or PNG, up to 5 images, 5 MB each";
  - immediate validation with `validateImages` from `utils/validation.js`: rejected files are not added, and their messages are shown under the picker.

  Use rem/Tailwind only.
- [X] T057 [P] [US3] Create `client/src/components/ui/ImageGallery.jsx`. It renders `attachments` as a responsive grid of `thumbnailUrl` buttons (`alt` = file name, width/height from the DTO to avoid layout jumps). Clicking one opens the existing `Modal` with the full `url` image, scaled to fit the screen. It renders nothing for an empty list.
- [X] T058 [US3] In `client/src/features/tickets/NewTicketPage.jsx`, add an `ImagePicker` under Description (react-hook-form `Controller` or `useState`) labelled "Screenshots (optional)", and send `images` with `createTicket`. Show `errors.images` from the server under the picker. Show `upload_failed` and `request_too_large` messages in the form.
- [X] T059 [US3] In `client/src/features/tickets/components/CommentForm.jsx`, add an `ImagePicker`. The body is valid when it has text **or** images are chosen (`commentRules(hasImages)`). Send `{ body, images }` and clear both after success.
- [X] T060 [US3] In `client/src/features/tickets/components/ReopenDialog.jsx`, add an optional `ImagePicker` ("Add screenshots (optional)") and send its files with `reopenTicket`.
- [X] T061 [US3] In `client/src/features/tickets/components/Conversation.jsx`, render `<ImageGallery attachments={c.attachments} />` under each comment's text, and render the text paragraph only when `c.body` is not empty.
- [X] T062 [US3] In `client/src/features/tickets/TicketDetailPage.jsx`, render `<ImageGallery attachments={ticket.attachments} />` inside the description section, under the text.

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

- [X] T088 [P] [US5] Create `client/src/components/ui/FormErrorSummary.jsx`. It shows a red rounded box (`role="alert"`) listing messages that belong to no field, rendering nothing when empty. Use it for the leftover messages returned by `applyServerErrors` (FR-141).
- [X] T089 [P] [US5] Create `client/src/components/ui/PasswordChecklist.jsx`. It takes `password` and shows three live rows ("At least 8 characters", "Contains a letter", "Contains a number"), each with a check or a dot icon and `aria-live="polite"`.
- [X] T090 [US5] Redesign `client/src/features/auth/RegisterPage.jsx` (FR-142):
  - keep `AuthCard`, with the subtitle "Create an account to submit and track support tickets.";
  - fields grouped with hints: Name ("As you'd like agents to address you"), Email ("We'll send a verification link here"), Password (`PasswordInput`, which already has a show/hide toggle, plus `PasswordChecklist` under it), Confirm password;
  - all rules from `utils/validation.js`, with `useForm({ mode: 'onTouched' })`;
  - server errors via `applyServerErrors` + `FormErrorSummary`, keeping the existing `email_taken` reset link;
  - a full-width primary button "Create account" with a loading state, and "Already have an account? Sign in";
  - check the layout at 20rem width.

  Update the "Check your email" state to the same polish.
- [X] T091 [P] [US5] In `client/src/features/auth/LoginPage.jsx`, use `emailRules`, a `required` password message "Password is required.", `mode: 'onTouched'` and `FormErrorSummary` for non-field errors such as `invalid_credentials`.
- [X] T092 [P] [US5] In `client/src/features/auth/ForgotPasswordPage.jsx`, use `emailRules`, `mode: 'onTouched'` and `FormErrorSummary`.
- [X] T093 [P] [US5] In `client/src/features/auth/ResetPasswordPage.jsx`, use `passwordRules`, `confirmPasswordRules`, `PasswordChecklist`, `mode: 'onTouched'` and `FormErrorSummary`.
- [X] T094 [P] [US5] In `client/src/features/admin/components/UserFormModal.jsx`, use `nameRules`/`emailRules`, give the role field a specific message ("Choose a role."), and use `mode: 'onTouched'`, `applyServerErrors` and `FormErrorSummary`.
  - *Note (US5):* categories stay optional, as the API allows: the first agent must exist before any category can be created. US6 (T118) replaces this field with a required single category.
- [X] T095 [P] [US5] In `client/src/features/admin/components/CategoryFormModal.jsx`, use `categoryNameRules`, give the default agent the message "Choose the default agent for this category.", and use `mode: 'onTouched'`, `applyServerErrors` and `FormErrorSummary`.
- [X] T096 [US5] In `client/src/features/tickets/NewTicketPage.jsx`, use `titleRules`, `descriptionRules` and `categoryRules`, `mode: 'onTouched'`, add a hint under Description ("Include what you expected, what happened, and any error messages"), and use `applyServerErrors` + `FormErrorSummary` in place of the manual loop.
- [X] T097 [US5] In `client/src/features/tickets/components/CommentForm.jsx`, take the title from `useAuth().user.role`: "Add a comment" (Customer) or "Reply to customer" (Agent/Admin). Set the button to "Post comment" / "Send reply", add placeholder text, use `mode: 'onTouched'` and `applyServerErrors` + `FormErrorSummary`. Update the top comment (FR-145).
- [X] T098 [US5] In `client/src/features/tickets/components/ReopenDialog.jsx`, use `FormErrorSummary` for leftover server messages.
- [X] T099 [US5] Redesign `client/src/features/tickets/components/Conversation.jsx` (FR-144):
  - a new prop `currentUserId`;
  - a heading "Conversation" with the comment count;
  - chat-style rows: an initials avatar, then a bubble with author name, a role badge for **every** role (Customer / Agent / Admin, colors as in `Layout`'s `roleBadge`), and `formatDateTime`;
  - the viewer's own messages aligned right with an indigo tint, others left in white (on phones both full width, with a "You" label instead of right alignment);
  - re-open reasons get an amber "Re-open reason" label and an amber left border;
  - text keeps line breaks (`whitespace-pre-wrap`), with images via `ImageGallery`;
  - remove the "No replies yet." branch.
- [X] T100 [US5] In `client/src/features/tickets/TicketDetailPage.jsx`, render `<Conversation comments={ticket.comments} currentUserId={user.id} />` only when `ticket.comments.length > 0` (FR-143). Check the `user` object's id field name in `auth/AuthContext.jsx` / the `/auth/me` response.

**Checkpoint**: quickstart S5 passes.

---

## Phase 8: User Story 6 — One department per agent (Priority: P2)

**Goal**: Every agent belongs to exactly one category, which works as their department. Customers and admins have none. A category cannot be deleted while agents other than its default agent are still in it; deleting it leaves the default agent with no department until an admin gives them one. Agents with several categories are converted automatically on startup.

**Independent Test**: quickstart S7.

**Decisions (2026-11-30)**:
- Stored as one `CategoryId` on the user, replacing the `CategoryIds` list.
- Deleting a category is blocked while it has agents other than its default agent.
- Existing agents keep one category automatically: the one they are default agent of, otherwise the first.
- Editing a category: its default agent must already be in it. Creating (or restoring) a category: the default agent may be an agent with no department, or one who is not the default agent of their current department, and they move into the new one.

### Documents

- [X] T105 [US6] Update the 002 documents. **Why:** the code must follow written rules.
  - `spec.md`: add **User Story 6 – One department per agent** and FR-146–FR-151:
    - FR-146: every agent belongs to exactly one category (department); customers and admins to none.
    - FR-147: an agent with no department (only possible after their department was deleted) sees only tickets assigned to them, until an admin gives them one.
    - FR-148: deleting a category is refused with `422 category_has_agents` while agents other than its default agent belong to it; when it is deleted, its default agent is left with no department.
    - FR-149: an existing category's default agent must belong to it. A new or restored category's default agent may be an agent with no department, or one who is not the default agent of their current department; they move into the new category.
    - FR-150: reassigning a ticket means choosing an agent; the ticket's category becomes that agent's department. Agents with no department cannot be chosen.
    - FR-151: on startup, an agent stored with several categories keeps one: the one they are default agent of, otherwise the first.

    Add edge cases for FR-147 and FR-148. Add FR-016, FR-025 and FR-026 to "Changes to the 001 specification".
  - `data-model.md`: User gets `categoryId: ObjectId | null` instead of `categoryIds`; describe the startup conversion.
  - `contracts/rest-api.md`:
    - user create/update requests and `UserDto` use `categoryId`;
    - `AgentDto` becomes `{ id, name, categoryId, categoryName, isDefaultAgent }`;
    - `POST /tickets/{id}/assign` takes only `{ agentId }`;
    - `DELETE /categories/{id}` can answer `422 category_has_agents`.
  - `quickstart.md`: add **S7**:
    1. a multi-category agent from before ends up in one department;
    2. moving an agent between departments;
    3. deleting a category that still has agents is refused;
    4. deleting it after moving them leaves the default agent with no department;
    5. reassigning moves the ticket to the agent's department.

### Back end

- [X] T106 [US6] In `API/Models/Entities/User.cs`, replace `List<string> CategoryIds` with `[BsonRepresentation(BsonType.ObjectId)] public string? CategoryId { get; set; }`, commented "The agent's department; null for customers and admins, and for an agent whose department was deleted". **Why:** one department per agent is clearer as one field than as a list limited to one (FR-146).
- [X] T107 [US6] In `API/Data/DatabaseInitializer.cs`:
  - Replace the `CategoryIds` user index with one on `CategoryId`. Drop the old `categoryIds_1` index first, ignoring "index not found".
  - Add a one-time conversion that runs before the indexes are created:
    1. read raw `BsonDocument`s from the users collection that still have a `categoryIds` field;
    2. for each one, pick the category whose `defaultAgentId` is that user (and not deleted), otherwise the first id in the list;
    3. `$set` `categoryId` and `$unset` `categoryIds`;
    4. log each converted user id with the kept category.

  **Why:** existing agents keep working after the change (FR-151). Raw documents are needed because the `User` class no longer has the old field.
- [X] T108 [US6] In `API/Services/Common/CurrentUserInfo.cs`, change `IReadOnlyList<string> CategoryIds` to `string? CategoryId`.
  - `API/Controllers/Infrastructure/ClaimsPrincipalExtensions.cs`: read it with `FindFirst(CategoryClaimType)?.Value`.
  - `API/Controllers/AuthController.cs`: add the claim only when `user.CategoryId` is not null.

  **Why:** the cookie carries the department like before, now as one value. An old cookie with several category claims still works: only the first one is read until the next sign-in.
- [X] T109 [US6] In `API/Helpers/Tickets/TicketRules.cs`, an agent's `VisibilityFilter` becomes "assigned to them OR (`CategoryId` set AND ticket in that category)". `CanView` follows the same rule. **Why:** agents see their department's tickets plus anything assigned to them; an agent with no department sees only their own (FR-147).
- [X] T110 [US6] Change `API/DTOs/Tickets/AssignTicketRequest.cs` to `{ [Required] string AgentId }`. **Why:** the category now follows from the chosen agent (FR-150).
- [X] T111 [US6] In `API/Services/Tickets/TicketService.cs`:
  - **`AssignAsync`**: load the target user. If they are not an Agent, have no `CategoryId`, or their category is deleted, throw `AgentNotEligible`. Otherwise set `AssignedAgentId` and `CategoryId` to the agent's department.
  - **`AgentCategoryFilter`** (scope `category`): the agent's own department. A `categoryId` query that is not their department is 403. An agent with no department gets an empty result.

  **Why:** FR-150 and the department queue.
- [X] T112 [US6] Users DTOs:
  - `AdminUserRequests.cs`: `CreateUserRequest`/`UpdateUserRequest` take `string? CategoryId`.
  - `UserDto`: carries `string? CategoryId`.
  - `AgentDto`: becomes `record AgentDto(string Id, string Name, string? CategoryId, string? CategoryName, bool IsDefaultAgent)`.

  **Why:** the contract shapes from T105. `IsDefaultAgent` lets the category form know who may move.
- [X] T113 [US6] In `API/Services/Users/UserService.cs`:
  - Replace `CheckCategoriesAsync` with `CheckCategoryAsync(role, categoryId)`: an Agent needs an existing, not-deleted category ("Choose a department for this agent."); other roles always get `null`.
  - In `UpdateAsync`, a category's default agent may not change role or department ("Choose another default agent for {category} first.", the existing `AgentIsDefault`).
  - `ListAgentsAsync(categoryId)` filters with `Eq`, and fills `CategoryName` and `IsDefaultAgent` with one categories query.
  - `ListAsync` maps the single id.

  **Why:** FR-146 and the existing default-agent rule, for one department.
  - *Note (US6):* the department is required only once at least one category exists; before that an agent can be invited without one (bootstrap: a category needs an existing default agent). Also in FR-146.
- [X] T114 [P] [US6] Add `CategoryHasAgents()` to `API/Services/Common/AppException.cs`: 422 `category_has_agents`, "Move this category’s agents to another category first." **Why:** the documented error for FR-148.
- [X] T115 [US6] In `API/Services/Categories/CategoryService.cs`:
  - **`CreateAsync`**: the default agent must be an Agent who has no department, or who is not the default agent of their current one (otherwise `AgentIsDefault`). After the insert, move them with `Set(u => u.CategoryId, category.Id)`.
  - **`UpdateAsync`**: the default agent must already have `CategoryId == category.Id` (otherwise `AgentNotEligible`), so nobody moves here.
  - **`DeleteAsync`**: if any agent other than the default agent has `CategoryId == id`, throw `CategoryHasAgents`. Otherwise soft delete as today and set the default agent's `CategoryId` to null.
  - **`ToDtosAsync`**: count agents with `In(u => u.CategoryId, ids)`.
  - Replace `AddAgentToCategoryAsync` with `MoveAgentToCategoryAsync`.

  Update the class comments. **Why:** FR-148 and FR-149.
- [X] T116 [US6] In `API/Services/Users/AdminSeeder.cs`, give each sample agent one category. An existing sample agent gets `CategoryId` only if theirs is null. **Why:** the seeder must create valid data under FR-146.
- [X] T117 [US6] Run `dotnet build` and fix every remaining `CategoryIds` use the compiler reports.

### Front end

- [X] T118 [US6] In `client/src/api/users.js` and `client/src/features/admin/components/UserFormModal.jsx`:
  - a single **Department** select, shown and required only for agents ("Choose a department for this agent.");
  - send `categoryId`.

  In `AdminUsersPage.jsx`, show the department name, or a "No department" badge for an agent without one.
- [X] T119 [US6] In `client/src/features/admin/components/CategoryFormModal.jsx`, the default-agent picker depends on the mode:
  - **Edit**: `listAgents(category.id)`, only this department's agents.
  - **Create**: `listAgents()` filtered to agents with no department or `!isDefaultAgent`. Label agents who will move: "Ann (moves from Billing)".
- [X] T120 [US6] In `client/src/features/admin/AdminCategoriesPage.jsx`, show the `category_has_agents` message in the delete confirmation instead of a generic error toast.
- [X] T121 [US6] In `client/src/features/agent/CategoryTicketsPage.jsx`:
  - remove the category switcher; the page shows the agent's own department, titled with its name;
  - an agent with no department sees the empty state "You are not in a department yet. Ask an admin to add you to one."
- [X] T122 [US6] In `client/src/features/tickets/components/ReassignDialog.jsx` and `client/src/api/tickets.js`:
  - choose only an agent, shown as "Name — Department" and grouped by department;
  - leave out agents with no department;
  - `assignTicket(ticketId, { agentId })`.
- [X] T123 [US6] Run `npm run lint` and `npm run build` in `client/`.

**Checkpoint**: quickstart S7 passes. In Atlas, no user document has a `categoryIds` field left.

---

## Phase 9: User Story 7 — Restore a deleted category on purpose (Priority: P3)

**Goal**: Creating a category whose name belongs to a deleted category does not fail with a confusing "name taken". The admin is asked whether to restore the old one. Accepting brings it back with its old tickets; cancelling saves nothing.

**Independent Test**: quickstart S8.

**Decision (2026-11-30)**: a separate endpoint, `POST /categories/{id}/restore { defaultAgentId }`, because a restore does not create anything, it only sets `IsDeleted` back to false. The default agent is the one the admin already chose in the create form, so a category always has a valid default agent and is never in a half-restored state. The old name is kept; the admin can rename it afterwards with the normal edit.

```text
POST /categories { name: "billing", defaultAgentId: "a1" }  → 409 category_deleted_exists { categoryId: "c9" }
"A deleted category called Billing exists. Restore it?"      → [Restore] [Cancel]
POST /categories/c9/restore { defaultAgentId: "a1" }         → 200 CategoryDto (Billing, old tickets included)
```

- [X] T124 [US7] Update the 002 documents. **Why:** the code must follow written rules.
  - `spec.md`: add **User Story 7** and FR-152–FR-154:
    - FR-152: creating a category whose name (ignoring case and surrounding spaces) belongs to a deleted category answers `409 category_deleted_exists` with that category's `categoryId`. Nothing is saved.
    - FR-153: `POST /categories/{id}/restore` with a `defaultAgentId` brings a deleted category back: same id and name, its old tickets included, with that default agent (who must meet the create rule of FR-149, and moves into it). A category that does not exist or is not deleted answers 404.
    - FR-154: a name used by a category that is not deleted still answers `409 name_taken`. Renaming a category to a deleted category's name also answers `409 name_taken`, because restoring is only offered when creating.
  - `contracts/rest-api.md`: document `category_deleted_exists` (with `categoryId`) and the restore endpoint (request, 200 `CategoryDto`, errors 400, 404, 422 `agent_not_eligible` / `agent_is_default`).
  - `quickstart.md`: add **S8**:
    1. delete "Billing";
    2. create "billing" → the question appears;
    3. Cancel → nothing is saved;
    4. Restore → "Billing" is back with the chosen default agent and its old tickets.
- [X] T125 [P] [US7] In `API/DTOs/Categories/CategoryRequests.cs`, add `public record RestoreCategoryRequest([Required] string DefaultAgentId);`, commented "Body of POST /categories/{id}/restore; the name is kept". **Why:** the restore only needs the agent.
- [X] T126 [P] [US7] Add `CategoryDeletedExists(string categoryId)` to `API/Services/Common/AppException.cs`: 409 `category_deleted_exists`, "A deleted category with this name already exists. Do you want to restore it?", with `categoryId` as an extra field. **Why:** a code the form can switch on, separate from `name_taken`, and the id it needs for the restore call.
- [X] T127 [US7] In `API/Services/Categories/CategoryService.cs`:
  - **`CreateAsync`**: after the default-agent check, look up a category with the same `NameNormalized`:
    - not deleted → `name_taken` (as today);
    - deleted → throw `CategoryDeletedExists(category.Id)`;
    - none → insert as today.
  - **`UpdateAsync`** (rename): keep checking every category, deleted ones included (`name_taken`).
  - **New `RestoreAsync(string id, RestoreCategoryRequest request, CancellationToken)`**:
    1. find the category by id with `IsDeleted == true`, otherwise `NotFound`;
    2. check the default agent with the same create rule as T115 (reuse that helper);
    3. `$set` `IsDeleted = false`, `DefaultAgentId` and `UpdatedAt`;
    4. move the agent into it (`MoveAgentToCategoryAsync`);
    5. log "Category {CategoryId} restored", then return `GetAsync(id)`.

  The unique index is unchanged: a restore reuses the same document, so names stay unique. **Why:** FR-152–FR-154.
- [X] T128 [US7] In `API/Controllers/CategoriesController.cs`, add `[HttpPost("{id}/restore")] Restore(string id, RestoreCategoryRequest request)` → 200 with the `CategoryDto`. Use the same admin-only policy as the other write actions. **Why:** the endpoint from the decision above.
- [X] T129 [US7] Front end:
  - In `client/src/api/categories.js`, add `restoreCategory(id, { defaultAgentId })`.
  - In `client/src/features/admin/components/CategoryFormModal.jsx`, on `category_deleted_exists` (create mode only), keep the modal open and show a confirm panel with the server's message and **Restore** / **Cancel**.
  - **Restore** calls `restoreCategory(error.categoryId, { defaultAgentId })` with the agent chosen in the form. It then toasts "Category “{name}” restored." and closes through `onSaved`, so the list reloads.
  - **Cancel** hides the panel so the admin can change the name. Errors from the restore (e.g. `agent_is_default`) show under the default-agent field or in `FormErrorSummary`.
- [X] T130 [US7] Run `dotnet build` in `API/`, and `npm run lint` and `npm run build` in `client/`.

**Checkpoint**: quickstart S8 passes.

---

## Phase 10: Polish & Cross-Cutting Concerns

### Follow-up: find tickets left in deleted categories (added 2026-11-30)

A deleted category's tickets stay visible to their customer, their assigned agent and admins, but the admin's Category filter only offers active categories, so an admin cannot list the tickets still sitting in a deleted one (for example to reassign them). The filter also offers deleted categories, marked "(deleted)".

- [X] T131 [P] Update the documents. **Why:** the code must follow written rules.
  - `spec.md`: add **FR-155**: "The admin's ticket list MUST let the admin filter by a deleted category too, labelled '(deleted)', so tickets left in it can be found and reassigned."
  - `contracts/rest-api.md`: `GET /categories?includeDeleted=true` (admins only; others get 403) returns deleted categories as well, sorted by name, each `CategoryDto` with a new `isDeleted` flag. Without the parameter, nothing changes.
  - `quickstart.md`: add a step to **S8**: after deleting "Billing" and before restoring it, Admin → All tickets → Category "Billing (deleted)" lists its old tickets.
- [X] T132 Back end:
  - In `API/DTOs/Categories/CategoryDto.cs`, add `bool IsDeleted` as the last field. Update the comment, which currently says deleted categories are never returned.
  - In `API/Services/Categories/CategoryService.cs`, `ListAsync(user, includeDeleted, ct)`:
    - with `includeDeleted`, only an Admin may ask (otherwise `Forbidden`);
    - the filter is then `Empty` instead of `!c.IsDeleted`;
    - `ToDtosAsync` and the customer projection fill `IsDeleted`.
  - In `API/Controllers/CategoriesController.cs`, `List` takes `[FromQuery] bool includeDeleted = false`.

  **Why:** FR-155. The default list stays exactly as it is, so the new-ticket form, the pickers and the agent's page never show deleted categories.
- [X] T133 Front end:
  - In `client/src/api/categories.js`, `listCategories({ includeDeleted } = {})` passes the query parameter.
  - In `client/src/features/admin/AdminTicketsPage.jsx`, load `listCategories({ includeDeleted: true })` and pass the categories to `TicketList` with deleted ones labelled `"{name} (deleted)"` and listed after the active ones.
  - No other caller changes.

  Then run `dotnet build`, `npm run lint` and `npm run build`.

### Final checks

- [X] T101 [P] Add a note under the title of `specs/001-support-ticket-system/spec.md`: "FR-008, FR-015, FR-018, FR-021–FR-023 and FR-028 are changed by `specs/002-reopen-notifications-attachments/spec.md`." Purpose: readers of 001 find the newer rules.
- [X] T102 Run `dotnet build` in `API/`: no errors, no new warnings (constitution merge gate).
- [X] T103 Run `npm run lint` (includes the no-px check) and `npm run build` in `client/`: both pass.
- [ ] T104 Walk through [quickstart.md](quickstart.md) S1–S11 end to end with two browsers and real mailboxes, and fix anything that fails. Run it after Phases 11 and 12.

### Future improvements (noted 2026-11-30, not planned — for the presentation)

- *(Done 2026-12-03, Phase 14: the close runs daily and emails hourly, with Hangfire. Still open from this note: the `{ status, resolvedAt }` index.)* **Run the automatic close hourly instead of every minute.** Emails need the every-minute check (the 1-hour delay should be accurate), but closing tickets doesn't: the re-open deadline is already exact, because `CanReopen` checks the time on every request; the job only decides how soon the status shows "Closed" afterwards. Plan:
  1. add an index `{ status, resolvedAt }` on tickets — today no ticket index starts with `status`, so each check reads every ticket;
  2. in `TicketBackgroundJob`, run the close step only when an hour has passed since the last one (still once at startup);
  3. update FR-162 / SC-109 and quickstart S10 ("within the hour"), and the customer's message for the short gap after the deadline.

  Hourly is how Zendesk runs its automations. Once a day was also considered, but rejected for now: a ticket could show "closing shortly" for up to a day, and it needs a chosen time zone plus catch-up logic when the API was off at that hour.
- *(Done 2026-12-03 with Hangfire, which runs each scheduled job once even with several API copies.)* **Several API servers.** The background job assumed one running copy of the API. With two or more, each copy runs the job, and the same email could go out twice. Fix then: claim notifications with one atomic update before sending, or run the job on one server only (or move to Hangfire/Quartz.NET).
- **Production email provider.** Move from Gmail SMTP (≈500 emails/day, not meant for apps) to Amazon SES, Brevo or Resend. Only the SMTP settings in user-secrets change; `SmtpEmailSender` stays the same.

---

## Phase 11: User Story 8 — Email only about updates still unread after an hour (Priority: P2)

**Goal**: No email per event any more. A background check runs every minute; a bell notification still unread 1 hour after it was created is emailed, together with all the user's other unread updates, in one email grouped by ticket. Account emails stay immediate.

**Independent Test**: quickstart S9, with `App:EmailDelayMinutes` set to 1 in development.

**Decision (2026-11-30)**: chosen over a once-a-day email so customers still hear about replies within about an hour. Sending the email is the bell's job now: one rule ("who gets a notification") instead of two tables. The background job is like a `setInterval` started with the server; it creates a fresh DI scope on each run, because the services it calls are scoped (one per request).

```text
10:00  agent replies         → notification (unread, emailedAt null)
10:05  agent replies again   → notification (unread, emailedAt null)
11:00  check: oldest is 60 min old → ONE email with both → emailedAt = 11:00 on both
       (read in the bell before 11:00 → no email)
```

- [X] T134 [US8] Update `spec.md`: User Story 8, FR-156–FR-160, FR-120–FR-122 and FR-125 marked as replaced, SC-102, clarifications, edge cases and assumptions (done 2026-11-30).
- [X] T135 [P] [US8] Update the other documents. **Why:** the code must follow written rules.
  - `data-model.md`: `notifications` gains `emailedAt` (date, null until emailed) and an index on `{ isRead, emailedAt, createdAt }`; "Who is told about what" says email follows the bell after 1 hour.
  - `contracts/emails.md`: remove the six ticket emails; add the **Updates** email: subject "You have {n} updates on your tickets" (or "New update on {ticket title}" for one), one summary row per ticket listing its messages, button "Open your tickets" → `{ClientBaseUrl}/tickets` (the ticket's page when there is only one ticket).
  - `quickstart.md`: add **S9**:
    1. set `App:EmailDelayMinutes` to 1;
    2. as an agent, reply to a customer who is signed out;
    3. within ~2 minutes the customer gets one email;
    4. reply twice more → one email with both;
    5. reply, and the customer opens the bell within the minute → no email.
- [X] T136 [P] [US8] In `API/Services/Settings/AppOptions.cs`, add `public int EmailDelayMinutes { get; set; } = 60;` with a comment ("how long a notification stays unread before it is emailed (FR-156)"). **Why:** a setting, so testing can use 1 minute.
- [X] T137 [P] [US8] In `API/appsettings.json`, add `"EmailDelayMinutes": 60` to the `App` section. **Why:** shows the setting where people look for it.
- [X] T138 [P] [US8] In `API/Models/Entities/Notification.cs`, add `public DateTime? EmailedAt { get; set; }`, commented "null until emailed; set even if the send failed, so it is never emailed twice (FR-158)". **Why:** remembers what was emailed.
- [X] T139 [US8] In `API/Data/DatabaseInitializer.cs`:
  - add an index `{ IsRead, EmailedAt, CreatedAt }` to the notification indexes (the job's search);
  - add `MarkOldNotificationsEmailedAsync`: `UpdateMany` notifications where the `emailedAt` field **does not exist** → set `EmailedAt = now`. New notifications always store the field (as null), so after the first start this finds nothing.

  **Why:** FR-158, and without it the first run would email everyone about old notifications.
- [X] T140 [US8] In `API/Services/Tickets/TicketEventPublisher.cs`, remove step 3 (`SendEmailsAsync`), the method, and the `EmailService`/`MongoDbContext` dependencies if no longer used; update the class comment (saved bell notification + live push only). **Why:** FR-156; requests also stop waiting for the mail server.
- [X] T141 [US8] In `API/Services/Email/EmailService.cs`, replace `SendTicketEmailAsync` with `SendUpdatesEmailAsync(User recipient, IReadOnlyList<Notification> notifications)`:
  - group by `TicketId`; one `EmailCard` summary row per ticket: label = ticket title, value = its messages joined with " · " (oldest first);
  - subject and button as in `contracts/emails.md` (T135);
  - remove `StatusMessage`, `Preview`, `PreviewLength` and the `TicketEmailKind` using if unused.

  The existing card template is reused; no new template file. **Why:** FR-157.
- [X] T142 [US8] Delete `API/Helpers/Email/TicketEmailRecipients.cs` (`TicketEmailKind` and the "who gets which email" table). **Why:** unused after T140–T141; `NotificationRecipients` is the one rule.
- [X] T143 [US8] In `API/Services/Notifications/NotificationService.cs`, add `SendDueEmailsAsync(CancellationToken)`:
  1. `due = now - EmailDelayMinutes`; find the distinct `RecipientId`s with `!IsRead && EmailedAt == null && CreatedAt <= due`;
  2. for each recipient: load the user (name, email); load **all** their `!IsRead && EmailedAt == null` notifications (newer ones too, so they don't get a second email minutes later), oldest first;
  3. `emailService.SendUpdatesEmailAsync(user, list)` (it logs and swallows failures);
  4. `UpdateMany` those ids → `EmailedAt = now`;
  5. log "Emailed {Count} updates to {UserId}".

  Inject `EmailService`, `IOptions<AppOptions>` and `TimeProvider`. **Why:** FR-156–FR-159.
- [X] T144 [US8] Create `API/Services/Background/TicketBackgroundJob.cs`: a `BackgroundService` using `PeriodicTimer(TimeSpan.FromMinutes(1))`. Each tick:
  - creates a scope from `IServiceScopeFactory`;
  - calls `NotificationService.SendDueEmailsAsync`;
  - catches and logs any exception, so one bad run never stops the loop.

  Run once right at start too, so emails missed while the API was stopped go out (FR-159). **Why:** the work must run without a user request.
- [X] T145 [US8] In `API/Program.cs`, add `builder.Services.AddHostedService<TicketBackgroundJob>();` next to the other services. **Why:** starts the job with the API.
- [X] T146 [US8] Run `dotnet build` in `API/` (no errors, no new warnings), then quickstart S9. (Build passed 2026-11-30: 0 errors, 0 warnings; S9 is a manual check.)

**Checkpoint**: quickstart S9 passes; creating, commenting or changing status sends no email at once.

---

## Phase 12: User Story 9 — Resolved tickets close automatically after 7 days (Priority: P2)

**Goal**: Agents stop at Resolved. The customer may re-open for 7 days; after that the same background job closes the ticket, and a Closed ticket can no longer be re-opened.

**Independent Test**: quickstart S10.

**Decision (2026-11-30)**: nobody closes by hand, admins included. The 7 days are a constant (`TicketRules.ReopenDays`). The automatic close is done by a **System** actor, because every event and notification records who did it; its id is an all-zero ObjectId, since notifications store the actor id as an ObjectId. Re-open and auto-close both use the date in their database filter, so at the deadline only one of them can win.

```text
Resolved (ResolvedAt = Nov 30) ── customer re-opens before Dec 7 ──► Re-opened → … → Resolved (new 7 days)
          └── Dec 7, check runs ──► Closed (by System) — no re-open any more
```

- [X] T147 [US9] Update `spec.md`: User Story 9, FR-161–FR-166, FR-102 and FR-104 changed, SC-109, clarifications, edge cases and assumptions (done 2026-11-30).
- [X] T148 [P] [US9] Update the other documents. **Why:** the code must follow written rules.
  - `data-model.md`: the "Ticket lifecycle" diagram (no manual Close; Resolved → Closed automatic after 7 days; re-open from Resolved only) and "Who can do what on a ticket".
  - `contracts/rest-api.md`:
    - `TicketPermissionsDto` gains `reopenUntil` (date or null);
    - `POST /tickets/{id}/status` no longer accepts `Closed`;
    - `POST /tickets/{id}/reopen` gains `422 reopen_period_ended`.
  - `quickstart.md`: add **S10**:
    1. resolve a ticket → the customer sees "You can re-open this ticket until …" and the agent sees no Close;
    2. in MongoDB Compass set its `resolvedAt` to 8 days ago → within a minute it is Closed, and the customer gets "closed automatically";
    3. the Closed ticket shows no Re-open button.
- [X] T149 [P] [US9] In `API/Services/Common/AppException.cs`, add `ReopenPeriodEnded()`: 422 `reopen_period_ended`, "This ticket can no longer be re-opened. Please submit a new ticket." **Why:** FR-163, a code the dialog can switch on.
- [X] T150 [P] [US9] In `API/Services/Common/CurrentUserInfo.cs`, add `public static readonly CurrentUserInfo System = new("000000000000000000000000", "System", UserRole.Admin, null);` with a comment. **Why:** FR-162, an actor for automatic actions.
- [X] T151 [P] [US9] In `API/DTOs/Tickets/TicketPermissionsDto.cs`, add `DateTime? ReopenUntil` as the last field (set for the customer on a Resolved ticket, otherwise null) and update the `CanReopen` comment. **Why:** FR-164.
- [X] T152 [US9] In `API/Helpers/Tickets/TicketRules.cs`:
  - `public const int ReopenDays = 7;`
  - `AllowedNext(Resolved)` → `[]` (FR-161);
  - `ReopenUntil(Ticket)` → `ResolvedAt + ReopenDays` when Resolved, else null;
  - `CanReopen(user, ticket, now)`: the customer's own ticket, Resolved, and `now < ReopenUntil`;
  - `GetPermissions(user, ticket, now)` passes `now` on and fills `ReopenUntil` (the customer only);
  - update the comments that say "no time limit" and "Closing is always a manual action".

  **Why:** FR-161, FR-163, FR-164; the rules stay in one static place.
- [X] T153 [US9] In `API/Helpers/Notifications/NotificationRecipients.cs`, for `StatusChanged`:
  - to Resolved: "Resolved. Re-open by {ReopenUntil:d MMM} if the problem isn't fixed, or it will close automatically.";
  - to Closed by `CurrentUserInfo.System`: "Your ticket was closed automatically";
  - other statuses as today.

  **Why:** FR-162, FR-165; the email reuses these messages (T141).
- [X] T154 [US9] In `API/Services/Tickets/TicketService.cs`:
  - pass `UtcNow` to every `GetPermissions`/`CanReopen` call;
  - `ChangeStatusAsync`: remove the `Closed` branch (no longer reachable);
  - `ReopenAsync`:
    - a Closed ticket, or a Resolved one past `ReopenUntil`, → `ReopenPeriodEnded()`;
    - the update filter becomes `Status == Resolved && ResolvedAt > now - ReopenDays`;
    - no match → `ReopenPeriodEnded()` if the deadline passed, otherwise `InvalidTransition([])` (already re-opened);
  - new `AutoCloseExpiredAsync(CancellationToken)`: find Resolved tickets with `ResolvedAt <= now - ReopenDays`. For each one, `FindOneAndUpdate` with the same filter → `Status = Closed`, `ClosedAt`, `UpdatedAt`. If it matched, log it and publish `StatusChanged` with `CurrentUserInfo.System` and `PreviousStatus: Resolved`.

  **Why:** FR-161–FR-163, FR-166 (`ResolvedAt` is already reset on every Resolve).
- [X] T155 [US9] In `API/Infrastructure/Background/TicketBackgroundJob.cs`, also call `TicketService.AutoCloseExpiredAsync` on each tick, **before** `SendDueEmailsAsync` and in its own try/catch. **Why:** FR-162 reuses the job from T144.
- [X] T156 [US9] Front end:
  - `client/src/features/tickets/components/TicketActions.jsx`: remove the `Closed` button entry; when `allowedNextStatuses` is empty on a Resolved ticket, show "Waiting for the customer — closes automatically on {date}" (from `ticket.resolvedAt` + 7 days) instead of an empty row.
  - `client/src/features/tickets/TicketDetailPage.jsx`:
    - next to the Re-open button: "You can re-open this ticket until {formatDate(permissions.reopenUntil)}.";
    - for the customer on a Closed ticket: "This ticket is closed. Please submit a new ticket if you need more help." with a link to `/tickets/new`.
  - `client/src/features/tickets/components/ReopenDialog.jsx`: on `reopen_period_ended`, toast the message, close the dialog and call `onReopened()`, so the page reloads as Closed.
- [X] T157 [US9] Run `dotnet build` in `API/`, and `npm run lint` and `npm run build` in `client/`, then quickstart S10. (All passed 2026-11-30; S10 is a manual check.)

**Checkpoint**: quickstart S10 passes; S1 still passes for a ticket within its 7 days.

---

## Phase 13: User Story 10 — Easier lists and admin tools (Priority: P3)

**Goal**: The ticket and user lists, the reassign dialog and the register form are quicker to use. No ticket rule changes. Built on 2026-12-02 from demo feedback, then written up here.

**Independent Test**: quickstart S11.

- [X] T158 [US10] Update `spec.md` (User Story 10, FR-167–FR-177, edge cases), `contracts/rest-api.md` (repeated `status`, `categoryId` for `scope=mine`, all-users list, invite admin) and `quickstart.md` (S11).
- [X] T159 [US10] In `API/Services/Tickets/TicketService.cs`, `ScopeFilter`: `("mine", Customer)` narrows by `query.CategoryId` when given (still inside the customer's own tickets). **Why:** FR-169.
- [X] T160 [P] [US10] New `client/src/components/ui/MultiSelect.jsx` (checkbox dropdown like `Select`; the "All …" row clears; keyboard support), used for Status in `client/src/features/tickets/components/TicketList.jsx`. **Why:** FR-167.
- [X] T161 [US10] `TicketList.jsx`: filters row above; a `besideSearch` slot first on the search line; optional `rowClassName`; skeleton on every load. **Why:** FR-168, FR-171, FR-173.
- [X] T162 [P] [US10] `client/src/features/tickets/components/ticketColumns.jsx`: new `id` (short id) and `created` columns; text columns cut with "…" via new `client/src/components/ui/OneLine.jsx`; dates on one line. `client/src/components/ui/Table.jsx`: `overflow-x-auto` and `rowClassName`. **Why:** FR-170.
- [X] T163 [US10] Pages: `client/src/features/admin/AdminTicketsPage.jsx` (ID first, Created instead of Updated, Created range beside search, several statuses from the URL, red rows and "· deleted" badge for deleted categories); `client/src/features/agent/AgentQueuePage.jsx` and `CategoryTicketsPage.jsx` (ID, Created, Created range); `client/src/features/tickets/MyTicketsPage.jsx` (ID, Created, Priority, Category, Sort, Created range). **Why:** FR-168, FR-170, FR-173.
- [X] T164 [P] [US10] `client/src/features/admin/DashboardPage.jsx`: "Active tickets" counts Open + In Progress + Re-opened and links to All tickets with the three ticked (`ticketsLink` writes repeated keys for a list). **Why:** FR-172.
- [X] T165 [P] [US10] `client/src/components/ui/DateRangePicker.jsx`: a clear (✕) button over the field when a range is set. **Why:** FR-177.
- [X] T166 [US10] `client/src/features/admin/AdminUsersPage.jsx`: tabs All users (default, Role column) · Customers · Agents · Admins, "Invite admin", Edit button aligned with the row text, skeleton on every load; `client/src/features/admin/components/UserFormModal.jsx`: `inviteRole` instead of always Agent. **Why:** FR-174, FR-171.
- [X] T167 [US10] `client/src/features/tickets/components/ReassignDialog.jsx`: category first, then that category's agents; "Choose a category" when the ticket's category was deleted. `client/src/components/ui/Select.jsx` also learned `<optgroup>` (it used to turn a group into one blank option, which broke the old grouped dialog). **Why:** FR-175.
- [X] T168 [P] [US10] Register: `client/src/features/auth/AuthCard.jsx` (`wide` option), `client/src/features/auth/RegisterPage.jsx` (two fields per row from 40rem), `client/src/components/ui/PasswordChecklist.jsx` (`inline` option). **Why:** FR-176.
- [X] T169 [US10] Run `dotnet build` in `API/`, and `npm run lint` and `npm run build` in `client/` (all passed 2026-12-02), then quickstart S11 (manual; restart the API first for T159).

**Checkpoint**: quickstart S11 passes; S1–S10 unchanged.

---

## Phase 14: Scheduled work with Hangfire (2026-12-03)

**Goal**: Replace the every-minute `BackgroundService` with Hangfire: close expired Resolved tickets **daily**, email unread updates **hourly**. Same rules (FR-156–FR-166), new schedule (FR-159, FR-162).

- [X] T170 Update `spec.md` (FR-159, FR-162, changes note), `plan.md` (Complexity Tracking: new packages), `quickstart.md` (S9/S10: trigger the job from the Hangfire dashboard) and this file.
- [X] T171 `API/API.csproj`: add `Hangfire.AspNetCore` and `Hangfire.Mongo`; raise `MongoDB.Driver` to 3.14.1 (needed by Hangfire.Mongo). **Why:** scheduled jobs with stored schedules, catch-up and a dashboard.
- [X] T172 New `API/Infrastructure/Background/HangfireJobs.cs`: `AddHangfireJobs()` (Mongo storage, prefix `hangfire`, migrate with backup, poll for queued jobs; Hangfire server) and `ScheduleRecurringJobs()` (`close-expired-tickets` → `TicketService.AutoCloseExpiredAsync`, `Cron.Daily()`; `email-unread-updates` → `NotificationService.SendDueEmailsAsync`, `Cron.Hourly()`). **Why:** FR-159, FR-162.
- [X] T173 Delete `API/Infrastructure/Background/TicketBackgroundJob.cs`. `API/Program.cs`: `AddHangfireJobs()` instead of `AddHostedService`, `ScheduleRecurringJobs()` after start-up seeding, `UseHangfireDashboard("/hangfire")` in Development (local requests only). Comments in `TicketService.cs`, `NotificationService.cs` and `TicketEventPublisher.cs` point at the new file.
- [X] T174 Run `dotnet build` in `API/` (0 errors, 0 warnings, 2026-12-03); then restart the API and check the dashboard lists both recurring jobs (manual).

**Checkpoint**: `/hangfire` shows `close-expired-tickets` (daily) and `email-unread-updates` (hourly); "Trigger now" on each works; S9 and S10 pass.

---

## Dependencies & Execution Order

### Phase dependencies

- **Setup (Phase 1)** → **Foundational (Phase 2)** → user stories → **Polish (Phase 10)**.
- **US6 (P2)**: needs Phase 2 only. Do it before US7, and before T094 (US5) if US5 is not done yet: T094 must then use the single Department select and its message "Choose a department for this agent.".
- **US7 (P3)**: needs US6 (T115 sets the default-agent rule that restore reuses).
- **US8 (P2, Phase 11)**: needs US4 (notifications) and US2 (EmailService). Do it before US9: it creates the background job.
- **US9 (P2, Phase 12)**: needs US8 (T144 job, T141 updates email) and US1 (re-open).
- **US10 (P3, Phase 13)**: needs US6 (one category per agent), US7 (deleted categories) and US9 (statuses); front end only except T159.
- **Final checks (T102–T104)** run last, after Phase 13.
- **US1 (P1)**: needs Phase 2 only.
- **US2 (P1)**: needs Phase 2. It reads `TicketStatus.Reopened`/`TicketEventKind.Reopened` labels, so do it **after US1** (T010) to avoid editing labels twice.
- **US3 (P2)**: needs US1 (T021 `ReopenAsync`, T029 `ReopenDialog`), because it adds images to the re-open flow.
- **US4 (P2)**: needs Phase 2. It is independent of US2 and US3, and can run in parallel with them by another developer. It edits the same publisher as US2 (T036 vs T075), so merge carefully.
- **US5 (P3)**: needs US1 (ReopenDialog) and US3 (ImageGallery in Conversation) for T098–T100. T088–T095 can start any time after Phase 2.

### Within a story

Enums/entities → DTOs → helpers → services → controllers → `Program.cs` → front end. .NET tasks are done **one at a time** (Principle V); `[P]` only means "no dependency", not "do at once".

### Files touched by several tasks (always in ID order)

- `API/Services/Tickets/TicketService.cs`: T008, T021, T051, T071, T154
- `API/Services/Tickets/TicketEventPublisher.cs`: T006, T036, T075, T140
- `API/Program.cs`: T007, T054, T076, T145
- `API/Services/Categories/CategoryService.cs`: T115, T127, T132
- `API/Services/Common/AppException.cs`: T020, T048, T114, T126, T149
- `API/Infrastructure/Background/TicketBackgroundJob.cs`: T144, T155
- `API/Data/DatabaseInitializer.cs`: T139 (and earlier US6 tasks)
- `client/src/features/admin/components/CategoryFormModal.jsx`: T095, T119, T129
- `API/Controllers/CategoriesController.cs`: T128, T132
- `client/src/api/categories.js`: T129, T133
- `API/Controllers/TicketsController.cs`: T022, T052
- `API/Helpers/Tickets/TicketMapper.cs`: T019, T050
- `client/src/features/tickets/TicketDetailPage.jsx`: T030, T062, T087, T100, T156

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
7. **US6** departments (S7), then **US7** restore (S8).
8. **US8** emails for unread updates (S9), then **US9** automatic close (S10).
9. Phase 10 final checks, then merge.

Each story is usable on its own once its checkpoint passes; later stories only add to earlier ones.
