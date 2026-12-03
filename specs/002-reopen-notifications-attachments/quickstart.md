# Quickstart & Validation: Re-open, Attachments, Status Emails & Live Notifications

**Feature**: [spec.md](spec.md) | **Contracts**: [contracts/](contracts/)

Manual checks (no automated tests in v1). Run every scenario before merging.

## Prerequisites

1. Everything from `specs/001-support-ticket-system/quickstart.md` (MongoDB Atlas, SMTP user secrets, seeded admin and dev agent).
2. A free Cloudinary account. Add its credentials to the API's user secrets (never to `appsettings*.json`):

   ```powershell
   cd API
   dotnet user-secrets set "Cloudinary:CloudName" "<cloud name>"
   dotnet user-secrets set "Cloudinary:ApiKey" "<api key>"
   dotnet user-secrets set "Cloudinary:ApiSecret" "<api secret>"
   ```

3. Restore and run:

   ```powershell
   dotnet run --project API          # https://localhost:7227
   cd client; npm install; npm run dev   # http://localhost:5173
   ```

4. Have test images ready: two PNGs and one JPG under 5 MB, one image over 5 MB, a `.gif`, a `.pdf`, and a
   text file renamed to `fake.jpg`.
5. Use two browsers (or one normal + one private window) to be signed in as two users at once.

## Scenarios

### S1 — Re-open replaces follow-up (Story 1)

1. As the agent, move a ticket Open → In Progress → Resolved.
2. As its customer, open the ticket: there is **no** "Submit a follow-up ticket" button and no "Follow-up to" detail; there **is** a "Re-open ticket" button.
3. Click it, enter `bad` → the form shows "Tell us why you are re-opening the ticket (at least 10 characters)." and does not submit.
4. Enter a real reason and attach one PNG → status badge shows **Re-opened**; the reason is the newest message, labelled "Re-open reason", with its image.
5. As the agent: the ticket is in "My queue" with status Re-opened, the comment box is available, and the status menu offers only **In Progress**.
6. Move it In Progress → Resolved; as the customer re-open it again → works (within the 7 days; a Closed ticket can no longer be re-opened, see S10).
7. Open `/tickets/new` → no related-ticket field or banner.
8. Send `POST /tickets/{id}/reopen` from Swagger as the agent → `403`. For an Open ticket as the customer → `422 invalid_transition`.

### S2 — Emails (Story 2)

Check the inboxes after each step (customer and agent addresses must be real mailboxes).

| Step | Customer gets | Agent gets |
|------|---------------|-----------|
| Customer creates a ticket | Ticket received | New ticket assigned to you |
| Agent → In Progress | Your ticket is now In Progress | — |
| Agent comments | New reply on your ticket (with preview) | — |
| Customer comments | — | — (bell only) |
| Agent → Resolved | Your ticket is now Resolved (mentions re-open) | — |
| Customer re-opens | You re-opened your ticket | Ticket re-opened (with reason) |
| Agent reassigns to agent B | — | Agent B: New ticket assigned to you |

- All emails, plus a verification email (register a new user) and a password-reset email, use the same card design. Open at least one in a web client, a desktop client and a phone.
- Register with the name `<b>Bold</b>` → the email shows the text literally, not bold.
- Stop SMTP (wrong password in user secrets), change a status → the change still succeeds; the API log has a "Could not send TicketStatusChanged email" entry without the body.

### S3 — Image attachments (Story 3)

1. New ticket with two PNGs and one JPG → images appear under the description; clicking one opens it full size.
2. Try to add the `.gif`, the `.pdf`, and the >5 MB image in the picker → each is refused immediately, with its file name in the message.
3. Try to add a 6th image → "You can attach up to 5 images."
4. Bypass the browser checks (Swagger `POST /tickets` with `fake.jpg`) → `400` with `errors.images` naming `fake.jpg`.
5. Comment with only an image and no text → accepted. Comment with neither → "Write a message or attach an image."
6. Copy an image URL from the ticket's JSON, sign in as a different customer, call `GET /tickets/{id}` → `404`, and the response never contains the URL. In the Cloudinary console the asset type is **authenticated**.
7. Temporarily break `Cloudinary:ApiSecret`, submit a ticket with an image → `503 upload_failed`; no ticket is created.

### S4 — Live bell and live conversation (Story 4)

1. Customer (browser A) on "My tickets"; agent (browser B) opens that customer's ticket and comments → A's bell count goes up within 5 s without a refresh.
2. A opens the bell → newest first, unread highlighted, ticket title and "x minutes ago". Click it → ticket opens, count goes down.
3. Both A and B have the ticket open. B changes the status → A's badge and details update without a refresh. A comments → B's conversation shows it at once, and B's bell goes up.
4. A posts a comment → A's own bell does **not** go up.
5. Sign A out, have B comment twice, sign A back in → bell shows 2 unread.
6. Open the same user in two tabs; "Mark all as read" in one → the other tab's count is 0 too.
7. Stop the API for ~10 s and start it again → the client reconnects on its own; make a change from B → A still receives it.
8. As an admin, watch the bell while agents and customers work on tickets not assigned to the admin → nothing arrives.
9. From the browser console of a customer, call `JoinTicket` with another customer's ticket id → returns `false`; no `ticketChanged` events arrive for it.

### S5 — Front-end improvements (Story 5)

1. Register page at 20rem width (DevTools 320 px device): heading, explanation, labelled fields with hints, live password checklist (8+ characters, a letter, a number) ticking as you type, show/hide toggle, confirm password, sign-in link; no horizontal scroll.
2. Submit every form empty, then with values that are too long or wrongly formatted: each field shows a message naming the field and rule (e.g. "Title is required (up to 150 characters)."), shown when leaving the field and cleared once fixed.
3. Register with an existing email → message under the email field, with a reset-password link; no raw codes anywhere.
4. A ticket with no comments shows **no** "Conversation" section; one with comments shows author, role badge, time, images; your own messages look different; the re-open reason is labelled.
5. The comment box title reads "Add a comment" (customer) and "Reply to customer" (agent/admin).

### S7 — One category per agent (Story 6)

1. Before updating, give an agent two categories. Start the API: the log shows the agent converted, and in Atlas their user document has `categoryId` and no `categoryIds`.
2. Admin → Users → edit that agent: one **Category** select, required; move them to another category and save. The users list shows the new category.
3. Admin → Categories → delete a category that still has another agent besides its default agent → refused with "Move this category’s agents to another category first."
4. Move that other agent away, then delete the category → it succeeds; its default agent shows "No category" and, signed in, sees only tickets assigned to them and an empty category queue.
5. As an agent, reassign a ticket to an agent in another category → the ticket's category changes to that agent's category.

### S8 — Restore a deleted category (Story 7)

1. Delete "Billing" (move its other agents first).
2. New category "billing" with any available default agent → the form shows "A deleted category with this name already exists. Do you want to restore it?" with Restore / Cancel; the categories list is unchanged.
3. Cancel → the panel closes, nothing is saved, the name can be changed.
   Admin → All tickets → Category filter offers "Billing (deleted)" after the active categories; choosing it lists Billing's old tickets (FR-155). The new-ticket form does **not** offer it.
4. Back in Categories, create "billing" again → Restore → "Category “Billing” restored."; it is back in the list (old name), with the chosen default agent, who now works in it; its old tickets show "Billing" and appear in that agent's category page.
5. Create "Billing" again → "A category with this name already exists." (it is active now).

### S9 — Emails only for unread updates (Story 8)

Set `App:EmailDelayMinutes` to 1 (e.g. `dotnet user-secrets set "App:EmailDelayMinutes" 1` in `API/`) and restart the API. The email job runs hourly; to test without waiting, open the Hangfire dashboard at `http://localhost:5001/hangfire` → **Recurring jobs** → `email-unread-updates` → **Trigger now**.

1. Create a ticket as a customer → no "ticket received" email. Sign the customer out.
2. As the agent, reply → no email at once; after the delay, trigger the job → the customer gets **one** email "New update on {title}" listing the reply.
3. As the agent, reply twice quickly, and change the status to In Progress → after the delay, trigger the job → **one** email listing all three under that ticket.
4. Sign the customer in, keep the app open; as the agent, reply, and the customer opens the bell within the minute → no email.
5. Restart the API → nothing old is emailed again.
6. Forgot password still sends its email right away.

Set the delay back (remove the secret) when done.

### S10 — Automatic close after 7 days (Story 9)

1. As the agent, move a ticket to Resolved → the status actions show "Waiting for the customer — closes automatically on {date}"; there is no Close button.
2. As its customer, open the ticket → "You can re-open this ticket until {date}" next to the Re-open button. The bell says "Resolved. Re-open by {date} if the problem isn't fixed, or it will close automatically."
3. In MongoDB Compass, set that ticket's `resolvedAt` to 8 days ago. Open the Hangfire dashboard (`http://localhost:5001/hangfire`) → **Recurring jobs** → `close-expired-tickets` → **Trigger now** (it runs daily on its own): it becomes **Closed** (no page refresh needed if it is open), and the customer gets "Your ticket was closed automatically".
4. The Closed ticket shows "This ticket is closed. Please submit a new ticket if you need more help." and no Re-open button.
5. Resolve another ticket, open the Re-open dialog as the customer, then set `resolvedAt` to 8 days ago; submit → "This ticket can no longer be re-opened. Please submit a new ticket.", and the page shows it as Closed.
6. Re-open a ticket within its 7 days (S1), let the agent resolve it again → a new deadline 7 days from now.

### S11 — Easier lists and admin tools (Story 10)

1. Admin → All tickets: tick **Open** and **Re-opened** in Status → only those two statuses are listed; untick both → all statuses.
2. Set a Created range → the list narrows; click its clear button (✕) → back to "Any date". While each list loads, a skeleton shows instead of the old rows.
3. The list shows a short id (e.g. `#b8ce4f`, full id on hover) and a Created column; a long title ends in "…" and shows in full on hover.
4. Dashboard → click **Active tickets** → All tickets opens with Open, In Progress and Re-opened ticked, and the count matches.
5. Delete a category that still has tickets (move its extra agents first) → in All tickets those rows are tinted red with "{name} · deleted".
6. Open a ticket → **Reassign** → pick another category → only its agents are listed; the current agent shows "(assigned now)" and can't be picked; the amber note says the category will change.
7. Users → **All users** shows everyone with a Role column; **Admins** → **Invite admin** → the new admin gets the invitation email and appears as Pending.
8. As a customer: My tickets offers Status (several), Priority, Category, Sort and Created; picking a category shows only your tickets in it (restart the API first).
9. Sign out → Register on a laptop: the form fits without scrolling (two fields per row); on a phone-width window the fields stack.

### S6 — Regression and gates

- Dashboard shows a Re-opened count; the ticket list status filter offers Re-opened.
- `dotnet build` has no errors and no new warnings; `npm run lint` (including the no-px check) passes; `npm run build` succeeds.
