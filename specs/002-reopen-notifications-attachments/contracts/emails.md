# Email Contract

**Feature**: [../spec.md](../spec.md) | **Decision**: [../research.md](../research.md) R24

Every email has a subject, a plain-text body, and an HTML body built from the one card template
`API/Services/Email/Templates/card.html`.

## Card layout (top to bottom)

1. Header band: app name "Ticket System".
2. Title (the headline, e.g. "Your ticket is now In Progress").
3. Greeting: "Hi {recipient name},".
4. Message: one or two sentences; for comments and re-opens, a quoted block with the text (≤ 300 chars for
   comment previews, followed by "…" if cut; the full re-open reason up to 2,000 chars).
5. Summary table (Updates email only): one row per ticket — the ticket title, then its updates.
6. One button, which links to the relevant page.
7. Note in small grey text (optional).
8. Footer: "You are receiving this because you have an account on Ticket System." and the year.

Width ≤ 600 px (a fixed email-client convention; this is server-side HTML, not front-end source, so the
front-end "no px" rule does not apply), table layout, inline styles, system fonts. Every inserted value is
HTML-encoded.

## Emails

| Key | Trigger | To | Subject | Button → link |
|-----|---------|----|---------|---------------|
| `EmailVerification` | register / resend | user | Verify your email address | Verify email → `/verify-email?...` |
| `PasswordReset` | forgot password | user | Reset your password | Choose a new password → `/reset-password?...` |
| `Invitation` | admin creates user | user | You have been invited to the Support Ticket System | Set your password → `/reset-password?...` |
| `TicketUpdates` | background check: a notification unread for 60 min (US8) | the notifications' recipient | You have {n} updates on your tickets — or, for one ticket, New update on {title} | Open your tickets → `/tickets` (one ticket: Open ticket → `/tickets/{id}`) |

The account emails above are sent right away. Ticket emails are only sent as **TicketUpdates** (FR-156–FR-160);
the six per-event ticket emails (TicketReceived, TicketAssigned, TicketStatusChanged, TicketReopened,
TicketReopenConfirmation, TicketReply) were removed on 2026-11-30.

**TicketUpdates content**:

- Title: "You have {n} new updates" (or "You have a new update").
- Message: "Here is what happened on your tickets since you last checked."
- Summary: one row per ticket, oldest first — label = ticket title, value = that ticket's notification messages
  (e.g. "Sara replied to your ticket · Status changed to Resolved"), joined with " · ".
- It contains every unread, not yet emailed notification of the recipient at that moment.
- US9: the Resolved update reads "Resolved. Re-open by {date} if the problem isn't fixed, or it will close
  automatically.", and an automatic close reads "Your ticket was closed automatically".

Failures are logged with the email key and recipient id only (never the body), and never fail the
user's action.
