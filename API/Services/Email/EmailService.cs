using API.Helpers.Email;
using API.Infrastructure.Email;
using API.Infrastructure.Settings;
using API.Models.Entities;
using Microsoft.Extensions.Options;

namespace API.Services.Email;

// Writes every email the app sends (subject, plain text, HTML) and hands it to IEmailSender.
// All of them share one card design (Services/Email/Templates/card.html, filled by
// Helpers/Email/EmailTemplate). Account emails go out right away; ticket news goes out as one
// "updates" email for notifications still unread after an hour (US8). A failed send is logged and
// swallowed: the user's action already succeeded (FR-024, FR-159).
public class EmailService(IEmailSender sender, IOptions<AppOptions> options, ILogger<EmailService> logger)
{
    // ---------- Account emails ----------

    // throwOnFailure: true when called from a Hangfire job, so a failed send throws and Hangfire retries
    // it; false (the default) logs the failure and carries on, as every other email does.
    public Task SendEmailVerificationAsync(User user, string token, bool throwOnFailure = false) =>
        SendLinkEmailAsync(user, "EmailVerification",
            subject: "Verify your email address",
            intro: "Confirm your email address to start submitting support tickets.",
            link: BuildLink("verify-email", user.Id, token),
            buttonText: "Verify email",
            note: "This link is valid for 24 hours. If you did not create an account, you can ignore this email.",
            throwOnFailure: throwOnFailure);

    public Task SendPasswordResetAsync(User user, string token, bool throwOnFailure = false) =>
        SendLinkEmailAsync(user, "PasswordReset",
            subject: "Reset your password",
            intro: "We received a request to reset your password.",
            link: BuildLink("reset-password", user.Id, token),
            buttonText: "Choose a new password",
            note: "This link is valid for 1 hour. If you did not ask for this, you can ignore this email.",
            throwOnFailure: throwOnFailure);

    // Invitations reuse the reset-password page: the invited user picks their first password there.
    public Task SendInvitationAsync(User user, string token, bool throwOnFailure = false) =>
        SendLinkEmailAsync(user, "Invitation",
            subject: "You have been invited to the Support Ticket System",
            intro: $"An administrator created a {user.Role} account for you. Choose a password to sign in.",
            link: BuildLink("reset-password", user.Id, token),
            buttonText: "Set your password",
            note: "This link is valid for 72 hours.",
            throwOnFailure: throwOnFailure);

    // ---------- Updates email (US8, FR-156–FR-158) ----------

    // One email with all of a user's unread, not yet emailed notifications, grouped by ticket.
    // The background job picks the notifications; this method only writes the email.
    // GroupBy works like Object.groupBy in JS: one group per ticket, in the order first seen.
    public Task SendUpdatesEmailAsync(User recipient, IReadOnlyList<Notification> notifications)
    {
        var byTicket = notifications
            .OrderBy(n => n.CreatedAt)
            .GroupBy(n => n.TicketId)
            .ToList();

        var count = notifications.Count;
        var oneTicket = byTicket.Count == 1 ? byTicket[0].First() : null;

        var subject = oneTicket is not null
            ? $"New update on {oneTicket.TicketTitle}"
            : $"You have {count} updates on your tickets";

        var card = new EmailCard(
            Title: count == 1 ? "You have a new update" : $"You have {count} new updates",
            Greeting: $"Hi {recipient.Name},",
            Message: "Here is what happened on your tickets since you last checked.",
            Quote: null,
            // One row per ticket: its title, then its updates joined with " · ".
            Summary: byTicket
                .Select(g => new KeyValuePair<string, string>(
                    g.First().TicketTitle,
                    string.Join(" · ", g.Select(n => n.Message))))
                .ToList(),
            ButtonText: oneTicket is not null ? "Open ticket" : "Open your tickets",
            ButtonUrl: oneTicket is not null
                ? $"{ClientBaseUrl}/tickets/{Uri.EscapeDataString(oneTicket.TicketId)}"
                : $"{ClientBaseUrl}/tickets",
            Note: "You get this email because these updates were still unread in the app after an hour.");

        return TrySendAsync(recipient, "TicketUpdates", subject, EmailTemplate.RenderText(card), EmailTemplate.RenderHtml(card));
    }

    // ---------- Helpers ----------

    private string ClientBaseUrl => options.Value.ClientBaseUrl.TrimEnd('/');

    // Links point at the React app, which reads userId and token from the query string and calls the API.
    private string BuildLink(string page, string userId, string token) =>
        $"{ClientBaseUrl}/{page}?userId={Uri.EscapeDataString(userId)}&token={Uri.EscapeDataString(token)}";

    // The three account emails: greeting, one sentence, a button, and a note — no ticket summary.
    private Task SendLinkEmailAsync(User user, string emailType, string subject, string intro,
        string link, string buttonText, string note, bool throwOnFailure = false)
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

        return TrySendAsync(user, emailType, subject, EmailTemplate.RenderText(card), EmailTemplate.RenderHtml(card),
            throwOnFailure);
    }

    // No CancellationToken on purpose: the change is already saved, so the email should still go out
    // even if the browser disconnects. The log has the recipient id and email type, never the body,
    // which may contain a token that would let anyone reading the logs use the link.
    // throwOnFailure: rethrow after logging, so a Hangfire job counts as failed and is retried.
    private async Task TrySendAsync(User recipient, string emailType, string subject, string textBody, string htmlBody,
        bool throwOnFailure = false)
    {
        try
        {
            await sender.SendAsync(recipient.Email, subject, textBody, htmlBody);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not send {EmailType} email to user {UserId}", emailType, recipient.Id);
            if (throwOnFailure)
            {
                throw;
            }
        }
    }
}
