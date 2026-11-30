using API.Controllers.Hubs;
using API.Data;
using API.Helpers.Email;
using API.Helpers.Notifications;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Email;
using API.Services.Notifications;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace API.Services.Tickets;

// The one place that reacts to ticket changes (research R25). TicketService calls PublishAsync after
// every successful save; this class then runs the side effects — emails (US2), bell notifications
// and live page updates (US4). Like an Express "afterSave" hook that fans out to several handlers.
//
// Every side effect runs through RunSafelyAsync: a failure is logged and swallowed, because the
// user's change is already saved and must not be reported as failed (FR-125).
public class TicketEventPublisher(
    MongoDbContext db,
    EmailService emailService,
    NotificationService notifications,
    IHubContext<NotificationHub> hub,
    ILogger<TicketEventPublisher> logger)
{
    // No CancellationToken on purpose (same reason as EmailService.TrySendAsync): the change is saved,
    // so the follow-up work should still finish even if the browser disconnects mid-request.
    public async Task PublishAsync(TicketEvent ticketEvent)
    {
        // Structured logging: {Kind}, {TicketId}, {UserId} become searchable fields in the JSON log,
        // not just text (like passing an object to a logger in Node instead of a template string).
        logger.LogInformation("Ticket event {Kind} on {TicketId} by {UserId}",
            ticketEvent.Kind, ticketEvent.Ticket.Id, ticketEvent.Actor.UserId);

        // Fast steps first, so bells and open pages update before the (slower) emails go out.
        // 1. Bell notification: at most one person per event; saved, then pushed (FR-130, FR-132).
        if (NotificationRecipients.For(ticketEvent) is { } bell)
        {
            await RunSafelyAsync("notification", ticketEvent, () =>
                notifications.CreateAsync(ticketEvent, bell.RecipientId, bell.Type, bell.Message));
        }

        // 2. Tell everyone viewing this ticket to reload it (FR-135). Only the id and kind are sent:
        //    the page re-fetches GET /tickets/{id}, so permissions are always checked by the REST API.
        //    A brand-new ticket has no viewers yet, so Created is skipped.
        if (ticketEvent.Kind != TicketEventKind.Created)
        {
            await RunSafelyAsync("ticket push", ticketEvent, () =>
                hub.Clients.Group(NotificationHub.TicketGroup(ticketEvent.Ticket.Id))
                    .SendAsync("ticketChanged", new { ticketId = ticketEvent.Ticket.Id, kind = ticketEvent.Kind.ToString() }));
        }

        // 3. Emails (FR-120–FR-122).
        await RunSafelyAsync("email", ticketEvent, () => SendEmailsAsync(ticketEvent));
    }

    // FR-120–FR-122: who gets which email comes from TicketEmailRecipients; this method only loads the
    // people and the category name, then sends one email at a time.
    private async Task SendEmailsAsync(TicketEvent ticketEvent)
    {
        var emails = TicketEmailRecipients.For(ticketEvent);
        if (emails.Count == 0)
        {
            return;
        }

        var ids = emails.Select(e => e.RecipientId).Distinct().ToList();

        // One query for all recipients, reading only the fields an email needs — password and token
        // hashes are never loaded (like .select('name email role') in Mongoose).
        var recipients = await db.Users
            .Find(Builders<User>.Filter.In(u => u.Id, ids))
            .Project(u => new User { Id = u.Id, Name = u.Name, Email = u.Email, Role = u.Role })
            .ToListAsync();
        var byId = recipients.ToDictionary(u => u.Id);

        // Deleted categories are included on purpose: old tickets still show their category's name.
        var categoryName = await db.Categories
            .Find(c => c.Id == ticketEvent.Ticket.CategoryId)
            .Project(c => c.Name)
            .FirstOrDefaultAsync() ?? "—";

        foreach (var (kind, recipientId) in emails)
        {
            if (!byId.TryGetValue(recipientId, out var recipient))
            {
                logger.LogWarning("Ticket email {Kind} skipped: user {UserId} not found", kind, recipientId);
                continue;
            }

            // EmailService already logs and swallows send failures, so one bad address never stops
            // the next email.
            await emailService.SendTicketEmailAsync(kind, recipient, ticketEvent.Ticket, categoryName,
                ticketEvent.Actor.Name, ticketEvent.Text);
        }
    }

    // Runs one side effect and turns any exception into a log entry. Func<Task> is "a function that
    // returns a promise" — like passing `async () => { ... }` in JS and awaiting it inside try/catch.
    private async Task RunSafelyAsync(string step, TicketEvent ticketEvent, Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Ticket event {Kind} on {TicketId}: {Step} failed",
                ticketEvent.Kind, ticketEvent.Ticket.Id, step);
        }
    }
}
