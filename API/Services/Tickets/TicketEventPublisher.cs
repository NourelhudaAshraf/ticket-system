using API.Controllers.Hubs;
using API.Helpers.Notifications;
using API.Models.Enums;
using API.Services.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace API.Services.Tickets;

// The one place that reacts to ticket changes (research R25). TicketService calls PublishAsync after
// every successful save; this class then runs the side effects — the bell notification and live page
// updates (US4). Like an Express "afterSave" hook that fans out to several handlers.
// Emails are not sent here any more (US8): a notification still unread after an hour is emailed by
// the background job (Infrastructure/Background/TicketBackgroundJob.cs).
//
// Every side effect runs through RunSafelyAsync: a failure is logged and swallowed, because the
// user's change is already saved and must not be reported as failed (FR-125).
public class TicketEventPublisher(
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
