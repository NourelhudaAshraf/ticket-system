using API.Helpers.Email;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Settings;
using Microsoft.Extensions.Options;

namespace API.Services.Email;

// Writes every email the app sends (subject, plain text, HTML) and hands it to IEmailSender.
// All of them share one card design (Services/Email/Templates/card.html, filled by
// Helpers/Email/EmailTemplate). Emails go out right after the change is saved. A failed send is logged
// and swallowed: the user's action already succeeded (FR-024, FR-125).
public class EmailService(IEmailSender sender, IOptions<AppOptions> options, ILogger<EmailService> logger)
{
    // How much of a comment the reply email shows before "…" (contracts/emails.md).
    private const int PreviewLength = 300;

    // ---------- Account emails ----------

    public Task SendEmailVerificationAsync(User user, string token) =>
        SendLinkEmailAsync(user, "EmailVerification",
            subject: "Verify your email address",
            intro: "Confirm your email address to start submitting support tickets.",
            link: BuildLink("verify-email", user.Id, token),
            buttonText: "Verify email",
            note: "This link is valid for 24 hours. If you did not create an account, you can ignore this email.");

    public Task SendPasswordResetAsync(User user, string token) =>
        SendLinkEmailAsync(user, "PasswordReset",
            subject: "Reset your password",
            intro: "We received a request to reset your password.",
            link: BuildLink("reset-password", user.Id, token),
            buttonText: "Choose a new password",
            note: "This link is valid for 1 hour. If you did not ask for this, you can ignore this email.");

    // Invitations reuse the reset-password page: the invited user picks their first password there.
    public Task SendInvitationAsync(User user, string token) =>
        SendLinkEmailAsync(user, "Invitation",
            subject: "You have been invited to the Support Ticket System",
            intro: $"An administrator created a {user.Role} account for you. Choose a password to sign in.",
            link: BuildLink("reset-password", user.Id, token),
            buttonText: "Set your password",
            note: "This link is valid for 72 hours.");

    // ---------- Ticket emails (FR-120, FR-121) ----------

    // One method for all six ticket emails; `kind` picks the wording. `text` is the comment body
    // (TicketReply) or the re-open reason (TicketReopened / TicketReopenConfirmation).
    public Task SendTicketEmailAsync(TicketEmailKind kind, User recipient, Ticket ticket, string categoryName,
        string actorName, string? text)
    {
        var title = ticket.Title;
        var status = StatusLabel(ticket.Status);

        // Each case returns a tuple: several values at once, like returning [a, b, c] and destructuring.
        var (subject, headline, message, quote, buttonText) = kind switch
        {
            TicketEmailKind.TicketReceived => (
                $"We received your ticket: {title}",
                "We received your ticket",
                "Thanks for contacting support. An agent has been assigned and will get back to you soon.",
                (string?)null,
                "View ticket"),

            TicketEmailKind.TicketAssigned => (
                $"New ticket assigned to you: {title}",
                "A ticket was assigned to you",
                "You are now the agent responsible for this ticket.",
                null,
                "Open ticket"),

            TicketEmailKind.TicketStatusChanged => (
                $"Your ticket is now {status}: {title}",
                $"Your ticket is now {status}",
                StatusMessage(ticket.Status),
                null,
                "View ticket"),

            TicketEmailKind.TicketReopened => (
                $"Ticket re-opened by {actorName}: {title}",
                "A ticket was re-opened",
                $"{actorName} re-opened this ticket. Their reason:",
                text,
                "Open ticket"),

            TicketEmailKind.TicketReopenConfirmation => (
                $"You re-opened your ticket: {title}",
                "You re-opened your ticket",
                "Your ticket is open again and the agent has been told. The reason you gave:",
                text,
                "View ticket"),

            TicketEmailKind.TicketReply => (
                $"New reply on your ticket: {title}",
                $"{actorName} replied to your ticket",
                "Here is the start of the reply:",
                Preview(text),
                "Read the reply"),

            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown ticket email."),
        };

        var card = new EmailCard(
            Title: headline,
            Greeting: $"Hi {recipient.Name},",
            Message: message,
            Quote: quote,
            Summary:
            [
                new("Title", title),
                new("Status", status),
                new("Priority", ticket.Priority.ToString()),
                new("Category", categoryName),
            ],
            ButtonText: buttonText,
            ButtonUrl: $"{ClientBaseUrl}/tickets/{Uri.EscapeDataString(ticket.Id)}",
            Note: null);

        return TrySendAsync(recipient, kind.ToString(), subject, EmailTemplate.RenderText(card), EmailTemplate.RenderHtml(card));
    }

    // ---------- Helpers ----------

    private string ClientBaseUrl => options.Value.ClientBaseUrl.TrimEnd('/');

    // Links point at the React app, which reads userId and token from the query string and calls the API.
    private string BuildLink(string page, string userId, string token) =>
        $"{ClientBaseUrl}/{page}?userId={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";

    // The three account emails: greeting, one sentence, a button, and a note — no ticket summary.
    private Task SendLinkEmailAsync(User user, string emailType, string subject, string intro,
        string link, string buttonText, string note)
    {
        var card = new EmailCard(
            Title: subject,
            Greeting: $"Hi {user.Name},",
            Message: intro,
            Quote: null,
            Summary: [],
            ButtonText: buttonText,
            ButtonUrl: link,
            Note: note);

        return TrySendAsync(user, emailType, subject, EmailTemplate.RenderText(card), EmailTemplate.RenderHtml(card));
    }

    private static string StatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.InProgress => "In Progress",
        TicketStatus.Reopened => "Re-opened",
        _ => status.ToString(),
    };

    private static string StatusMessage(TicketStatus status) => status switch
    {
        TicketStatus.InProgress => "An agent has started working on your ticket.",
        TicketStatus.Resolved =>
            "Your ticket has been marked as resolved. If the problem is not fixed, you can re-open it from the ticket page.",
        TicketStatus.Closed =>
            "Your ticket has been closed. If the problem comes back, you can re-open it from the ticket page.",
        _ => $"Your ticket's status changed to {StatusLabel(status)}.",
    };

    // First 300 characters of a comment, cut at a word boundary when possible, with "…" if shortened.
    private static string? Preview(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length <= PreviewLength)
        {
            return text;
        }

        var cut = text[..PreviewLength];
        var lastSpace = cut.LastIndexOf(' ');
        return (lastSpace > PreviewLength / 2 ? cut[..lastSpace] : cut).TrimEnd() + "…";
    }

    // No CancellationToken on purpose: the change is already saved, so the email should still go out
    // even if the browser disconnects. The log has the recipient id and email type, never the body,
    // which may contain a token that would let anyone reading the logs use the link.
    private async Task TrySendAsync(User recipient, string emailType, string subject, string textBody, string htmlBody)
    {
        try
        {
            await sender.SendAsync(recipient.Email, subject, textBody, htmlBody);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send {EmailType} email to user {UserId}", emailType, recipient.Id);
        }
    }
}
