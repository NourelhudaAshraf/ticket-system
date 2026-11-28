namespace API.Services.Tickets;

// The one place that reacts to ticket changes (research R25). TicketService calls PublishAsync after
// every successful save; this class then runs the side effects — emails (US2), bell notifications
// and live page updates (US4). Like an Express "afterSave" hook that fans out to several handlers.
//
// Every side effect runs through RunSafelyAsync: a failure is logged and swallowed, because the
// user's change is already saved and must not be reported as failed (FR-125).
public class TicketEventPublisher(ILogger<TicketEventPublisher> logger)
{
    // No CancellationToken on purpose (same reason as EmailService.TrySendAsync): the change is saved,
    // so the follow-up work should still finish even if the browser disconnects mid-request.
    public Task PublishAsync(TicketEvent ticketEvent)
    {
        // Structured logging: {Kind}, {TicketId}, {UserId} become searchable fields in the JSON log,
        // not just text (like passing an object to a logger in Node instead of a template string).
        logger.LogInformation("Ticket event {Kind} on {TicketId} by {UserId}",
            ticketEvent.Kind, ticketEvent.Ticket.Id, ticketEvent.Actor.UserId);

        // Emails (US2) and notifications + live pushes (US4) are added here later.
        return Task.CompletedTask;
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
