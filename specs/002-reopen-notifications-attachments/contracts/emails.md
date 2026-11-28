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
5. Ticket summary table (ticket emails only): Title, Status, Priority, Category.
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
| `TicketReceived` | ticket created | customer | We received your ticket: {title} | View ticket → `/tickets/{id}` |
| `TicketAssigned` | ticket created or reassigned | new assigned agent | New ticket assigned to you: {title} | Open ticket → `/tickets/{id}` |
| `TicketStatusChanged` | status → InProgress / Resolved / Closed | customer | Your ticket is now {status}: {title} | View ticket → `/tickets/{id}` |
| `TicketReopened` | customer re-opens | assigned agent | Ticket re-opened by {customer}: {title} (includes reason) | Open ticket → `/tickets/{id}` |
| `TicketReopenConfirmation` | customer re-opens | customer | You re-opened your ticket: {title} | View ticket → `/tickets/{id}` |
| `TicketReply` | agent or admin comments | customer | New reply on your ticket: {title} (includes preview) | Read the reply → `/tickets/{id}` |

Status-specific messages for `TicketStatusChanged`:

- **In Progress**: "An agent has started working on your ticket."
- **Resolved**: "Your ticket has been marked as resolved. If the problem is not fixed, you can re-open it from the ticket page."
- **Closed**: "Your ticket has been closed. If the problem comes back, you can re-open it from the ticket page."

Failures are logged with the email key and recipient id only (never the body), and never fail the
user's action.
