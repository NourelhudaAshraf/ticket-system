# Feature Specification: Re-open Status, Image Attachments, Status Emails & Live Notifications

**Feature Branch**: `002-reopen-notifications-attachments`

**Created**: 2026-11-28

**Status**: Draft

**Input**: User description: "Add a new status called Re-opened; the user must state a comment explaining why the ticket is re-opened, instead of the follow-up logic. Delete the follow-up logic. Enhance the card email template and put it in an HTML template. Add image attachments (JPG and PNG only, validated) to comments and to the description of a new ticket. Send an email on every status (opened, in progress, etc.). Add live updates so the notification icon refreshes with changes, including comments. Front end: more descriptive validation messages, better register page design, show the conversation section only when there are comments, improve the conversation view, and replace the 'Reply' title with a better one."

**Builds on**: `specs/001-support-ticket-system/spec.md`. Where this spec conflicts with 001, this spec wins (see "Changes to the 001 specification" below).

## Clarifications

### Session 2026-11-28

- Q: Which tickets should a customer be allowed to re-open? → A: Resolved and Closed tickets, with no time limit and no limit on how many times (Option A).
- Q: Should a new comment on a ticket also send an email, or only show up in the in-app bell? → A: Email the customer when the agent or an admin comments; agents get bell notifications only, no comment emails (Option B).
- Q: Should admins get bell notifications for activity on tickets that aren't assigned to them? → A: No; admins are notified only about tickets assigned to them as an agent (Option A).
- Q: Where should attached images be stored? → A: Cloudinary (project owner's requirement).

### Session 2026-11-30

- Q: Should every ticket event still send its own email right away? → A: No. A ticket email is sent only for a bell notification that is still unread 1 hour after it was created, and all of a user's unread updates go in one email (US8). This replaces the first 2026-11-28 answer about comment emails.
- Q: What about emails for actions the customer did themselves ("ticket received", "re-open confirmation")? → A: Dropped; they have no bell notification and the customer sees the result on screen.
- Q: Who closes a ticket? → A: Nobody by hand. A Resolved ticket closes automatically 7 days after it was resolved (US9).
- Q: How long can a customer re-open? → A: Only while the ticket is Resolved, within those 7 days. A Closed ticket can no longer be re-opened; the customer submits a new ticket. This replaces the first 2026-11-28 answer (no time limit).

## Changes to the 001 specification

- **FR-015 (status lifecycle)** is replaced by FR-101–FR-106 below: tickets can now be re-opened.
- **FR-018 (follow-up ticket)** is removed. Customers no longer submit a new ticket that references a Resolved or Closed ticket; they re-open the original ticket instead. The "related ticket" link on tickets is removed.
- **FR-008 (attachments)**, previously removed, is reintroduced in a narrower form: images only (FR-110–FR-116).
- **FR-021–FR-023 and User Story 3 (ticket-update notifications)**, previously removed, are reintroduced as status emails (FR-120–FR-125) and in-app live notifications (FR-130–FR-137).
- **FR-028 (dashboard)** now also counts the Re-opened status.
- **FR-016 (reassign)**, **FR-025 (users)** and **FR-026 (categories)** change with FR-146–FR-151: an agent belongs to exactly one category instead of one or more; reassigning picks an agent and the ticket follows to that agent's category; a category with agents other than its default agent cannot be deleted.
- **Changes inside this spec (2026-11-30)**: FR-120, FR-120a, FR-121, FR-122 and FR-125 (an email per event, sent right away) are replaced by FR-156–FR-160 (US8: one email for updates still unread after 1 hour). FR-102 and FR-104 change with FR-161–FR-166 (US9): agents no longer close tickets, Resolved tickets close automatically after 7 days, and re-opening is allowed only within those 7 days.
- **Changes inside this spec (2026-12-03)**: the scheduled work moves from a timer that ran every minute to **Hangfire** (FR-159, FR-162): emails for unread updates are sent by an **hourly** job, and expired Resolved tickets are closed by a **daily** job.
- **Changes inside this spec (2026-12-02)**: US10 refines the screens without changing any ticket rule. FR-142 (register page) gains a two-column layout (FR-176); FR-150 (reassign) gains a category-first dialog (FR-175); FR-155 (deleted categories in the admin list) gains a red highlight (FR-173). The users page gains "All users" and "Admins" tabs and admins can invite admins (FR-174); users are still never deleted.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Customer re-opens a ticket with a reason (Priority: P1)

A customer whose ticket was marked Resolved finds the problem is back or was not really fixed. Instead of creating a separate follow-up ticket, they re-open the original ticket. To do so they must write a comment explaining why. The ticket returns to the assigned agent's queue with status Re-opened, and the reason appears in the conversation.

**Why this priority**: It replaces the existing follow-up flow, which is being deleted. Without it, customers would have no way to continue a resolved issue.

**Independent Test**: Resolve a ticket as an agent, sign in as its customer, re-open it with a reason, and confirm the status is Re-opened, the reason shows in the conversation, and the agent sees it in their queue.

**Acceptance Scenarios**:

1. **Given** a customer viewing their own Resolved ticket, **When** they choose "Re-open ticket", enter a reason, and confirm, **Then** the ticket status becomes Re-opened and the reason is added to the conversation as their comment, marked as the re-open reason.
2. *(Changed by US9)* **Given** a customer viewing their own Closed ticket, **When** they look for a way to re-open it, **Then** none is offered; a Closed ticket is final (FR-163).
3. **Given** a customer trying to re-open a ticket, **When** they leave the reason empty or only whitespace, **Then** re-opening is refused and the message explains that a reason of at least 10 characters is required.
4. **Given** a Re-opened ticket, **When** the assigned agent opens it, **Then** they can comment and move it to In Progress, and from there continue the normal lifecycle (In Progress → Resolved, then Closed automatically after 7 days).
5. **Given** a Resolved or Closed ticket, **When** anyone views it, **Then** there is no "Submit a follow-up ticket" option anywhere, and no "Follow-up to" link is shown.
6. **Given** a ticket that is Open, In Progress, or already Re-opened, **When** the customer views it, **Then** no re-open option is offered.

---

### User Story 2 - Status and assignment emails (Priority: P1)

> **Changed by US8 (2026-11-30)**: scenarios 1–4a below describe the original per-event emails, which were replaced. Ticket emails are now one "updates" email for bell notifications still unread after 1 hour (FR-156–FR-160); the "Ticket received" and re-open confirmation emails no longer exist. Scenarios 5 and 6 still apply.

Customers and agents get an email whenever something important happens to a ticket: it is created, its status changes (Open, In Progress, Resolved, Closed, Re-opened), it is assigned to a new agent, or (for customers) the agent replies. Every email uses one consistent, branded card-style design.

**Why this priority**: Users currently have to keep checking the app to learn about progress; emails are the main way they hear about changes when they are not signed in.

**Independent Test**: Create a ticket, move it through every status and re-open it, and confirm that each step produces exactly one correctly worded email to the right people, all in the same card design.

**Acceptance Scenarios**:

1. **Given** a customer submits a ticket, **When** it is saved, **Then** the customer receives a "Ticket received" email and the assigned agent receives a "New ticket assigned to you" email.
2. **Given** an agent changes a ticket's status (to In Progress, Resolved, or Closed), **When** the change is saved, **Then** the ticket's customer receives an email naming the ticket, its new status, and a link to view it.
3. **Given** a customer re-opens a ticket, **When** it is saved, **Then** the assigned agent receives an email that includes the customer's re-open reason, and the customer receives a confirmation email.
4. **Given** a ticket is reassigned, **When** the change is saved, **Then** the newly assigned agent receives a "Ticket assigned to you" email.
4a. **Given** the assigned agent or an admin comments on a ticket, **When** the comment is saved, **Then** the ticket's customer receives a "New reply on your ticket" email with a short preview of the comment and a link to the ticket. **Given** the customer comments, **Then** no email is sent to the agent (they get a bell notification only).
5. **Given** any email the system sends (including verification, password reset, and invitation), **When** it is opened in a common email client, **Then** it displays the same card layout: app name header, title, message, ticket summary where relevant (title, status, priority), one clear action button, and a footer.
6. **Given** the email service fails, **When** a status change is saved, **Then** the change still succeeds and the failure is logged.

---

### User Story 3 - Image attachments on tickets and comments (Priority: P2)

When submitting a ticket, or writing a comment, a user can attach screenshots or photos (JPG or PNG only) to show the problem. Attached images appear with the ticket description or the comment, and anyone allowed to see the ticket can view them full size.

**Why this priority**: Screenshots make problems much faster to understand, but the system works without them.

**Independent Test**: Submit a ticket with two PNG screenshots, add a comment with one JPG, and confirm all three images display in the right places; try attaching a PDF and an oversized image and confirm both are refused with clear messages.

**Acceptance Scenarios**:

1. **Given** a customer filling in the new-ticket form, **When** they attach up to 5 JPG or PNG images of up to 5 MB each and submit, **Then** the ticket is saved and the images are shown below the description.
2. **Given** a user writing a comment on a ticket they may comment on, **When** they attach JPG or PNG images and post, **Then** the images are shown with that comment.
3. **Given** a user attaches a file that is not a JPG or PNG (e.g., PDF, GIF, a renamed .exe), **When** they try to submit, **Then** the file is refused with a message such as "photo.gif is not allowed. Only JPG and PNG images can be attached."
4. **Given** a user attaches an image larger than 5 MB, or more than 5 images, **When** they try to submit, **Then** the submission is refused with a message naming the file or the limit that was broken.
5. **Given** a user who is not allowed to see a ticket, **When** they try to open one of its images directly, **Then** access is denied.
6. **Given** a comment with images but no text, **When** the user posts it, **Then** it is accepted; a comment with neither text nor images is refused.

---

### User Story 4 - Live notification bell and live conversation (Priority: P2)

Every signed-in user has a notification bell in the header with a count of unread notifications. When something relevant happens — a new comment on one of their tickets, a status change, a re-open, or a new assignment — the bell updates immediately without refreshing the page. Opening the bell shows the latest notifications; clicking one opens the ticket and marks it read. When a user is looking at a ticket and someone else comments or changes its status, the conversation and status update on screen right away.

**Why this priority**: It makes the app feel responsive and removes the need to refresh, but emails (Story 2) already cover the essential "you have an update" need.

**Independent Test**: Sign in as a customer and the assigned agent in two browsers; have the agent comment and change status, and confirm the customer's bell count rises and the open ticket page shows the new comment and status without a refresh.

**Acceptance Scenarios**:

1. **Given** a customer is signed in on any page, **When** the assigned agent comments on or changes the status of the customer's ticket, **Then** the customer's bell count increases within a few seconds without a page refresh.
2. **Given** an agent is signed in, **When** a customer comments on or re-opens a ticket assigned to that agent, or a ticket is assigned to them, **Then** the agent's bell count increases within a few seconds.
3. **Given** a user opens the bell, **When** the list appears, **Then** it shows the most recent notifications (newest first) with a short message, ticket title, and how long ago it happened, and unread ones are visually distinct.
4. **Given** a user clicks a notification, **When** the ticket opens, **Then** that notification is marked read and the count decreases; a "Mark all as read" action clears the count.
5. **Given** a user is viewing a ticket, **When** another user adds a comment or changes the status, **Then** the new comment appears in the conversation and the status badge updates without a refresh.
6. **Given** a user was signed out when an event happened, **When** they next sign in, **Then** the notification is waiting in their bell.
7. **Given** a user performs an action themselves (e.g., posts their own comment), **When** it is saved, **Then** they do not receive a notification about their own action.

---

### User Story 5 - Clearer forms, better register page, and better conversation view (Priority: P3)

Users see validation messages that tell them exactly what is wrong and how to fix it. The register page looks polished and guides the user. On the ticket page, the conversation section only appears once there is at least one comment, it is easier to read who said what, and the comment box has a clear, context-appropriate title instead of "Reply".

**Why this priority**: Improves usability and polish; no new capability depends on it.

**Independent Test**: Submit each form with invalid input and confirm each field shows a specific message; view a ticket with no comments (no conversation section) and one with several comments (clear, readable conversation).

**Acceptance Scenarios**:

1. **Given** any form (register, sign in, reset password, new ticket, comment, re-open, admin forms), **When** a field is invalid, **Then** a message appears next to that field naming the field and the rule, e.g., "Password must be at least 8 characters and include a number", "Title is required (up to 150 characters)", "Enter a valid email address, like name@example.com".
2. **Given** the server rejects a submission, **When** the error comes back, **Then** the message is shown next to the relevant field (or at the top of the form if it is not tied to a field) in plain language, never as a raw error code.
3. **Given** a visitor opens the register page, **When** it loads, **Then** it shows a clear heading and short explanation, grouped fields with labels and hints, live password-rule feedback, a show/hide password toggle, a confirm-password field, and a link to sign in — and it works on a phone-width screen.
4. **Given** a ticket with no comments, **When** it is viewed, **Then** no empty conversation section is shown; only the comment box (if commenting is allowed) appears.
5. **Given** a ticket with comments, **When** it is viewed, **Then** each comment shows the author's name, role (Customer / Agent / Admin), time, text, and images; the viewer's own comments are visually distinguished from others'; and the re-open reason is labelled as such.
6. **Given** a user who may comment, **When** they see the comment box, **Then** it is titled for their role and context — "Add a comment" for customers and "Reply to customer" for agents and admins — instead of "Reply".

---

### User Story 6 - One category per agent (Priority: P2)

Every agent works in exactly one category, like a department. Admins choose that category when inviting or editing an agent, an agent's queue of category tickets is simply their category's tickets, and reassigning a ticket means picking an agent — the ticket moves to that agent's category.

**Why this priority**: Matches how support teams are organised and removes the confusion of agents spread over several categories.

**Independent Test**: [quickstart.md](quickstart.md) S7.

**Acceptance Scenarios**:

1. **Given** an admin inviting or editing an agent, **When** they save, **Then** exactly one category must be chosen ("Choose a category for this agent.").
2. **Given** an agent stored with several categories before this change, **When** the app starts, **Then** they keep one: the category they are default agent of, otherwise the first.
3. **Given** a category that still has agents other than its default agent, **When** the admin deletes it, **Then** the delete is refused with "Move this category's agents to another category first."
4. **Given** a category whose only agent is its default agent, **When** the admin deletes it, **Then** it is deleted and that agent is left with no category; they see only tickets assigned to them until an admin gives them one.
5. **Given** an agent or admin reassigning a ticket, **When** they pick an agent, **Then** the ticket's category becomes that agent's category.

---

### User Story 7 - Restore a deleted category on purpose (Priority: P3)

An admin who creates a category with the name of a deleted one is asked whether to bring the old one back, instead of getting a confusing "name already exists". Restoring keeps the old category (same name, its old tickets) with the default agent the admin just chose; cancelling saves nothing.

**Why this priority**: Avoids a confusing error and duplicate categories; rare in daily use.

**Independent Test**: [quickstart.md](quickstart.md) S8.

**Acceptance Scenarios**:

1. **Given** a deleted category "Billing", **When** the admin creates "billing", **Then** nothing is saved and they are asked "A deleted category with this name already exists. Do you want to restore it?".
2. **Given** that question, **When** they choose Restore, **Then** "Billing" is back with its old tickets and the default agent chosen in the form, who moves into it.
3. **Given** that question, **When** they choose Cancel, **Then** nothing changes and they can type another name.
4. **Given** an active category "Billing", **When** the admin creates "billing", **Then** they see "A category with this name already exists." as before.

---

### User Story 8 - Email only about updates still unread after an hour (Priority: P2)

Instead of one email per ticket event, a user is emailed only about bell notifications they have not read within 1 hour. All of their unread updates go into one email, grouped by ticket. Someone who is using the app sees the bell and gets no email; someone who is away gets one summary instead of many emails.

**Why this priority**: Fewer, more useful emails: less noise for users, fewer emails marked as spam, and fewer sends against the mail provider's limits.

**Independent Test**: [quickstart.md](quickstart.md) S9 (with the delay set to 1 minute).

**Acceptance Scenarios**:

1. **Given** an agent replies to a customer who is away, **When** the notification is still unread 1 hour later, **Then** the customer receives one email listing it, with a link to the ticket.
2. **Given** three unread notifications for the same user, the oldest created 1 hour ago, **When** the email goes out, **Then** it is one email listing all three, grouped by ticket.
3. **Given** a notification the user opened (marked read) within the hour, **When** the hour passes, **Then** no email is sent about it.
4. **Given** a notification that was already emailed, **When** later checks run, **Then** it is never emailed again.
5. **Given** a customer who submits or re-opens a ticket, **When** they do it, **Then** no confirmation email is sent (they see the result on screen).
6. **Given** sign-up, invitation or password-reset, **When** it happens, **Then** that email is still sent right away.

---

### User Story 9 - Resolved tickets close automatically after 7 days (Priority: P2)

Agents work a ticket up to Resolved. The customer then has 7 days to re-open it if the problem is not fixed. After 7 days the ticket closes automatically and can no longer be re-opened; a new problem needs a new ticket.

**Why this priority**: Keeps ticket lists clean without agents closing tickets by hand, and gives customers a clear deadline.

**Independent Test**: [quickstart.md](quickstart.md) S10.

**Acceptance Scenarios**:

1. **Given** an agent or admin on an In Progress ticket, **When** they look at the status actions, **Then** they can move it to Resolved; on a Resolved ticket there is no "Close" action.
2. **Given** a ticket resolved on Nov 30, **When** the customer views it, **Then** they see "You can re-open this ticket until Dec 7" with the Re-open button, and their Resolved notification (and its email) says the same.
3. **Given** a Resolved ticket whose 7 days have passed, **When** the background check runs, **Then** the ticket becomes Closed and the customer is told "Your ticket was closed automatically".
4. **Given** a Closed ticket, **When** its customer views it, **Then** there is no Re-open button, only "This ticket is closed. Please submit a new ticket if you need more help."
5. **Given** a ticket re-opened and resolved again, **When** it is resolved, **Then** a new 7-day period starts.
6. **Given** a customer who had the page open past the deadline, **When** they submit a re-open, **Then** it is refused with "This ticket can no longer be re-opened. Please submit a new ticket."

---

### User Story 10 - Easier lists and admin tools (Priority: P3)

Everyone finds tickets faster: the ticket lists share one set of filters (several statuses at once, priority, category, sort, a Created date range, search), show the ticket's short id and when it was created, and never show old results while new ones load. Admins see every user in one place, can invite other admins, reassign by picking a category and then one of its agents, and spot tickets left in deleted categories at a glance. Customers register on a shorter form.

**Why this priority**: Makes the existing features quicker to use; no new rules.

**Independent Test**: [quickstart.md](quickstart.md) S11.

**Acceptance Scenarios**:

1. **Given** any ticket list, **When** the user ticks Open and Re-opened in the Status filter, **Then** only tickets in those two statuses are listed; with nothing ticked, all statuses are listed.
2. **Given** the admin dashboard, **When** the admin clicks "Active tickets", **Then** All tickets opens with Open, In Progress and Re-opened ticked.
3. **Given** a customer with tickets in two categories, **When** they pick one category in My tickets, **Then** only their tickets in that category are listed, never anyone else's.
4. **Given** a Created date range is set, **When** the user clicks its clear button, **Then** the range is cleared and the list shows all dates again.
5. **Given** a ticket in a deleted category, **When** the admin views All tickets, **Then** its row is tinted red and its category shows as "{name} · deleted".
6. **Given** the Users page, **When** the admin opens it, **Then** "All users" lists every user with a Role column, and the Admins tab offers "Invite admin".
7. **Given** the Reassign dialog, **When** the user picks a category, **Then** only that category's agents are offered, and the agent who has the ticket now cannot be picked.
8. **Given** a laptop-size screen, **When** a visitor opens Register, **Then** the whole form fits without scrolling (two fields per row); on a phone the fields stack in one column.

---

### Edge Cases

- A customer tries to re-open a ticket that belongs to someone else → refused.
- An agent or admin tries to re-open a ticket → not offered; only the ticket's customer re-opens (agents simply continue working on Re-opened tickets).
- Two re-open attempts arrive at the same moment → only one takes effect; the second is refused because the ticket is no longer Resolved.
- A ticket is re-opened several times → allowed every time it is Resolved and within its 7 days (US9); each reason appears in the conversation.
- The ticket's assigned agent changes while a notification is in flight → the notification goes to whoever was assigned when the event happened.
- A user has the app open in several tabs → all tabs update their bell and open ticket page.
- The live connection drops (network loss) → the app reconnects automatically and refreshes the bell count; nothing is lost because notifications are stored.
- An image upload fails partway (e.g., network) → the ticket or comment is not saved and the user is told to try again; no half-saved post appears.
- A file has a .jpg name but is not actually an image → refused.
- Email sending fails or is slow → the user's action still succeeds immediately; failure is logged.
- Tickets created before this change that have a "related ticket" link → the link is simply no longer shown.
- An agent's category is deleted (they were its default agent) → they keep their assigned tickets, see no category queue, and show "No category" to admins until moved (FR-147).
- An admin tries to delete a category that still has other agents → refused until those agents are moved (FR-148).
- A category's default agent is moved to another category or stops being an agent → refused; another default agent must be chosen first.
- The API is not running when an email becomes due → it is sent at the next check after the API starts; nothing is lost.
- Notifications created before US8 → treated as already emailed (they were emailed under the old rule), so nobody gets a flood of old updates.
- A customer re-opens a ticket in the last seconds of the 7 days while the automatic close runs → only one wins; the other is refused.
- Resolved tickets older than 7 days when US9 is deployed → closed at the first check. Tickets already Closed stay closed and can no longer be re-opened.
- A filter changes while results are still loading → the list shows its loading skeleton, then only the new results (FR-171).
- A ticket's category was deleted and the Reassign dialog opens → the Category field shows "Choose a category" instead of a wrong name (FR-175).
- A title, name or category is longer than its column → it is cut with "…" and shown in full on hover; the row stays one line tall (FR-170).

## Requirements *(mandatory)*

### Functional Requirements

**Re-open status (replaces follow-up)**

- **FR-101**: System MUST add a ticket status **Re-opened**, so the statuses are Open, In Progress, Resolved, Closed, Re-opened.
- **FR-102** *(changed by US9)*: The ticket's customer MUST be able to re-open their own ticket while it is Resolved and less than 7 days have passed since it was resolved (FR-163), with no limit on how many times. Closed tickets cannot be re-opened. Agents and admins do not re-open tickets.
- **FR-103**: Re-opening MUST require a reason (at least 10 and at most 2,000 characters, not just whitespace). The reason MUST be saved as a comment by the customer in the ticket conversation, labelled as the re-open reason, and MAY include image attachments under the same rules as comments.
- **FR-104** *(changed by US9)*: The allowed transitions MUST be: Open → In Progress; In Progress → Resolved; Re-opened → In Progress (assigned agent or admin); Resolved → Re-opened (customer, with reason, within 7 days); Resolved → Closed (automatic only, FR-162). Any other transition MUST be refused with a message listing the allowed next statuses.
- **FR-105**: A Re-opened ticket MUST stay assigned to the same agent and MUST allow comments from the customer and the assigned agent, like an Open ticket.
- **FR-106**: The follow-up feature MUST be removed: no "Submit a follow-up ticket" action, no "related ticket" field on the new-ticket form, and no "Follow-up to" link on ticket pages. Resolved and Closed tickets remain read-only except for the re-open action.
- **FR-107**: Status filters (customer list, agent queue, search) and the admin dashboard counts MUST include Re-opened.

**Image attachments**

- **FR-110**: Users MUST be able to attach images when submitting a new ticket (shown with the description) and when posting a comment (including a re-open reason).
- **FR-111**: Only JPG/JPEG and PNG images MUST be accepted. The check MUST look at the file's actual content, not only its name.
- **FR-112**: Each image MUST be at most 5 MB, and at most 5 images MAY be attached to one ticket description or one comment.
- **FR-113**: The same rules MUST be checked in the browser (for immediate feedback) and on the server (as the source of truth). Refusals MUST name the file and the rule broken.
- **FR-114**: Attached images MUST be viewable only by users allowed to see the ticket. Images are shown as thumbnails and open full size on click.
- **FR-115**: A comment MUST contain text, at least one image, or both.
- **FR-116**: If any image in a submission is refused or fails to store, the whole ticket or comment MUST NOT be saved.

**Emails**

- **FR-120, FR-120a, FR-121, FR-122** *(replaced by FR-156–FR-160, US8)*: previously one email per ticket event, sent right away.
- **FR-123**: Every email (ticket emails and account emails: verification, password reset, invitation) MUST use one shared card-style design kept as a separate, editable HTML template rather than written inline: header with app name, title, greeting, message, an optional ticket summary (title, status, priority), one action button linking to the relevant page, and a footer. Each email MUST also have a plain-text version.
- **FR-124**: User-entered text placed in emails (names, ticket titles, re-open reasons) MUST be escaped so it cannot change the email's layout or inject content.
- **FR-125** *(replaced by FR-159, US8)*: previously ticket emails were sent right after the change was saved.

**In-app live notifications**

- **FR-130**: System MUST create a stored notification for a user when: a comment is added to a ticket they own (customer) or are assigned to (agent); their ticket's status changes; a ticket assigned to them is re-opened; a ticket is assigned to them.
- **FR-131**: A user MUST NOT receive a notification for their own action. Admins MUST NOT receive notifications for tickets that are not assigned to them.
- **FR-132**: Every signed-in page MUST show a notification bell with the count of unread notifications, updated within 5 seconds of the event without a page refresh.
- **FR-133**: Opening the bell MUST show the 20 most recent notifications, newest first, each with a message, the ticket title, relative time, and read/unread state, with a link to see older ones.
- **FR-134**: Clicking a notification MUST open the ticket and mark that notification read; users MUST be able to mark all as read.
- **FR-135**: While a user views a ticket, new comments and status changes made by others MUST appear on the page within 5 seconds without a refresh, but only for users allowed to see that ticket.
- **FR-136**: Live updates MUST only be delivered to signed-in users, and each user MUST only receive updates about tickets they are allowed to see.
- **FR-137**: If the live connection is lost, the app MUST reconnect automatically and refresh the unread count and any open ticket.

**Front-end improvements**

- **FR-140**: Every form field MUST show a specific, plain-language validation message next to the field that names the field and the rule (required, length limits, format, allowed file types/sizes) and how to fix it. Messages MUST appear when the user leaves the field or submits, and clear once fixed.
- **FR-141**: Server validation errors MUST be shown next to the matching field when they relate to one, otherwise in a summary at the top of the form; raw error codes MUST NOT be shown.
- **FR-142**: The register page MUST be redesigned with: a clear heading and one-line explanation; labelled fields with hints (name, email, password, confirm password); live password-rule checklist; show/hide password toggle; a clear primary button with a loading state; and a link to sign in. It MUST follow the existing responsive, mobile-first styling rules.
- **FR-143**: The ticket page MUST show the conversation section only when the ticket has at least one comment.
- **FR-144**: The conversation MUST show each comment's author name, role badge, timestamp, text (keeping line breaks), and image thumbnails; the viewer's own comments MUST be visually distinguished; re-open reasons MUST carry a "Re-open reason" label.
- **FR-145**: The comment box title MUST replace "Reply" with "Add a comment" for customers and "Reply to customer" for agents and admins.

**One category per agent (US6)**

- **FR-146**: Every agent MUST belong to exactly one category; customers and admins belong to none. Exception for a new system: while no category exists, an agent may be invited without one, because a category needs an existing agent as its default agent; creating that category with them as default agent moves them into it.
- **FR-147**: An agent with no category (only possible after their category was deleted) MUST see only tickets assigned to them until an admin gives them one.
- **FR-148**: Deleting a category MUST be refused (`422 category_has_agents`) while agents other than its default agent belong to it. When it is deleted, its default agent is left with no category.
- **FR-149**: An existing category's default agent MUST belong to it. A new or restored category's default agent MAY be an agent with no category, or one who is not the default agent of their current category; they move into the new category.
- **FR-150**: Reassigning a ticket MUST mean choosing an agent; the ticket's category becomes that agent's category. Agents with no category cannot be chosen.
- **FR-151**: On startup, an agent stored with several categories MUST keep one: the one they are default agent of, otherwise the first.

**Restoring a deleted category (US7)**

- **FR-152**: Creating a category whose name (ignoring case and surrounding spaces) belongs to a deleted category MUST answer `409 category_deleted_exists` with that category's `categoryId`. Nothing is saved.
- **FR-153**: `POST /categories/{id}/restore` with a `defaultAgentId` MUST bring a deleted category back: same id and name, its old tickets included, with that default agent (who must meet the create rule of FR-149, and moves into it). A category that does not exist or is not deleted answers 404.
- **FR-154**: A name used by a category that is not deleted MUST still answer `409 name_taken`. Renaming a category to a deleted category's name also answers `409 name_taken`, because restoring is only offered when creating.
- **FR-155**: The admin's ticket list MUST let the admin filter by a deleted category too, labelled "(deleted)", so tickets left in it can be found and reassigned. Every other category list (new-ticket form, pickers, agent pages) keeps showing active categories only.

**Emails for unread updates (US8)**

- **FR-156**: Ticket emails MUST be sent only for bell notifications (FR-130): a notification that is still unread **1 hour** after it was created MUST be emailed to its recipient. The delay MUST be a setting (`App:EmailDelayMinutes`, default 60).
- **FR-157**: When a user has an email due, all of their unread notifications not yet emailed MUST go into **one** email, grouped by ticket (ticket title, each update's message, link to the ticket), with one button to their tickets.
- **FR-158**: A notification MUST be emailed at most once. A notification marked read before it is due MUST NOT be emailed. Notifications created before this change MUST be treated as already emailed.
- **FR-159** *(changed 2026-12-03)*: Due emails MUST be found by a scheduled job that runs **every hour** inside the API (Hangfire), independent of any user request; a notification is therefore emailed between 1 and 2 hours after it was created. A failed send MUST be logged and MUST NOT be retried (the notification counts as emailed). If the API was stopped when a run was due, the job MUST run once when it starts again.
- **FR-160**: Account emails (verification, password reset, invitation) MUST still be sent right away. No email MUST be sent for a user's own action, so the former "ticket received" and "re-open confirmation" emails are removed.

**Automatic close after 7 days (US9)**

- **FR-161**: Agents and admins MUST NOT be able to close tickets by hand; their last step is Resolved.
- **FR-162**: A Resolved ticket MUST be closed automatically once **7 days** have passed since it was resolved (`ResolvedAt`), by a scheduled job that runs **once a day** (Hangfire, 00:00 UTC; changed 2026-12-03) (no person involved; the actor is shown as "System"). Re-opening already stops at the exact deadline (FR-163), so the daily run only decides when the status turns Closed. The customer MUST receive a bell notification "Your ticket was closed automatically", emailed under FR-156 if unread.
- **FR-163**: The customer MAY re-open only while the ticket is Resolved and its 7 days have not passed. Re-opening outside that period MUST be refused with `422 reopen_period_ended`, "This ticket can no longer be re-opened. Please submit a new ticket." A re-open and the automatic close at the same moment MUST NOT both succeed.
- **FR-164**: The ticket's permissions MUST include the re-open deadline (`reopenUntil`), and the ticket page MUST show it to the customer: "You can re-open this ticket until {date}." A Closed ticket MUST show "This ticket is closed. Please submit a new ticket if you need more help." instead of a Re-open button.
- **FR-165**: The customer's "Resolved" notification, and therefore its email, MUST state the deadline: "Resolved. Re-open by {date} if the problem isn't fixed, or it will close automatically."
- **FR-166**: Each time a ticket becomes Resolved again (after a re-open), a new 7-day period MUST start.

**Easier lists and admin tools (US10)**

- **FR-167**: The Status filter on every ticket list MUST allow several statuses at once (the API takes repeated `status` values); none ticked means all statuses.
- **FR-168**: Every ticket list (customer's My tickets, agent's My queue and My category, admin's All tickets) MUST offer: Status (several), Priority, Sort, a Created date range, and search (ticket id or words from the title). Admins and customers also get a Category filter. The filters sit in one row above the line with the Created range and the search box.
- **FR-169**: A customer's list (`scope=mine`) MUST honour `categoryId`, narrowing their own tickets to one category. It MUST never return another customer's ticket.
- **FR-170**: Ticket lists MUST show the ticket's short id (its last 6 characters, the full id on hover) and its Created date. The admin list shows Created instead of Updated (it is filtered by Created); agent and customer lists show both. Long titles, names and categories MUST be cut to one line with "…" (full text on hover); dates stay on one line; a table wider than the page scrolls sideways instead of cutting off its last column.
- **FR-171**: Ticket and user lists MUST show their loading skeleton on every load (filter, search, tab, page), never the previous results under new filters.
- **FR-172**: The dashboard's "Active tickets" number MUST count Open, In Progress and Re-opened tickets and link to All tickets with those three ticked.
- **FR-173**: In the admin's All tickets, a ticket whose category was deleted MUST be highlighted: a red row tint and a red "{category} · deleted" badge (hover: reassign the ticket to an active category). Extends FR-155.
- **FR-174**: The users page MUST have the tabs All users (the default, with a Role column), Customers, Agents and Admins. Admins MUST be able to invite admins ("Invite admin" on the Admins tab), with the same invitation email as agents. An admin still cannot remove their own Admin role, and users are still never deleted (FR-025).
- **FR-175**: The Reassign dialog MUST ask for a category first (starting on the ticket's current one, marked "current"), then list only that category's agents (`GET /agents?categoryId=`). The agent who has the ticket now is shown but cannot be picked; a note says when the ticket's category will change. Refines FR-150.
- **FR-176**: The register form MUST show two fields per row from 40rem wide (Name and Email, Password and Confirm password) with the password rules in one row underneath, so it fits on a laptop screen without scrolling; on phones the fields stack in one column. Refines FR-142.
- **FR-177**: Every date range filter MUST offer a one-click clear button when a range is set, in addition to the "Any date" option in its calendar.

### Key Entities *(include if feature involves data)*

- **Ticket** *(changed)*: gains the Re-opened status and a list of description image attachments; loses the related-ticket link.
- **Comment** *(changed)*: gains a list of image attachments and a flag (or type) marking it as a re-open reason.
- **Attachment** *(new)*: an image attached to a ticket description or a comment, stored in Cloudinary. Attributes: original file name, type (JPG or PNG), size, Cloudinary reference (public id and URL), uploaded by, uploaded date.
- **User** *(changed)*: an agent's list of categories becomes a single category, empty only when their category was deleted.
- **Notification** *(new)*: an in-app message for one user. Attributes: recipient, ticket, ticket title, type (new comment, status changed, re-opened, assigned), short message, actor (who caused it, or "System" for an automatic close), created date, read flag, emailed date (US8; empty until emailed).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-101**: A customer can re-open a resolved ticket, including writing a reason, in under 1 minute.
- **SC-102** *(changed by US8)*: 100% of notifications still unread after 1 hour are emailed within the following 2 minutes (while the API and email service are running), each user gets at most one email per check, 0 read notifications are emailed, and 0 notifications are emailed twice.
- **SC-109**: 100% of Resolved tickets are Closed within 2 minutes after their 7 days end (while the API is running), and 0 tickets are re-opened after their deadline.
- **SC-103**: Bell counts and open ticket pages reflect a new comment or status change within 5 seconds in at least 95% of cases, with no page refresh.
- **SC-104**: 100% of non-JPG/PNG files, files over 5 MB, and submissions over 5 images are refused, each with a message that names the file or the limit.
- **SC-105**: In a usability check, at least 9 of 10 users can fix an invalid form submission on their first retry using only the on-screen message.
- **SC-106**: A new visitor can complete the register form in under 2 minutes on a phone-width screen without horizontal scrolling.
- **SC-107**: No user can see a notification, live update, or image belonging to a ticket they are not allowed to see.
- **SC-108**: All emails render in the shared card design in at least three common email clients (e.g., web, desktop, mobile).

## Assumptions

- Only the ticket's customer re-opens tickets, while the ticket is Resolved and within 7 days of being resolved, with no limit on how many times (changed by US9).
- The 7-day period is fixed in code (`TicketRules.ReopenDays`); only the email delay is a setting, so it can be shortened for testing. Dates in messages are shown in UTC.
- The API runs as a single instance, so the background check never runs twice at the same time.
- A Re-opened ticket returns to its current assigned agent (no automatic reassignment), and the agent moves it to In Progress to continue work.
- Image limits (5 MB each, 5 per post) are reasonable defaults for screenshots.
- **Images are uploaded to and stored in Cloudinary** (required by the project owner; its credentials are kept in the API's development user secrets under `Cloudinary:CloudName`, `Cloudinary:ApiKey`, `Cloudinary:ApiSecret`). The app keeps only each image's Cloudinary reference and details (file name, type, size) with the ticket or comment. Images are never served from a location that could execute them.
- Existing tickets with a related-ticket link keep the stored value harmlessly but it is no longer shown or set; no data migration is required.
- Notifications are kept indefinitely in this version (no automatic clean-up); only the newest 20 are loaded at first.
- Admins receive in-app notifications only for tickets assigned to them as agents; they are not notified about every ticket.
- Ticket emails follow the bell (US8): whoever gets a notification is emailed about it if it stays unread for an hour, grouped into one email per user per check.
- The app stays deliberately simple (per the project constitution): no email queue or retries, no notification preferences/opt-out, no rate limiting.
- Validation message wording is improved in the front end; server validation rules themselves do not change except where this spec adds new ones (re-open reason, attachments).
