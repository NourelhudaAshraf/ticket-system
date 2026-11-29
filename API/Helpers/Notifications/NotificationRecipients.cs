using API.Models.Enums;
using API.Services.Tickets;

namespace API.Helpers.Notifications;

// "Who gets a bell message" for each ticket event (FR-130, FR-131, data-model.md "Who is told about
// what"). Static and DB-free; NotificationService saves and pushes.
//
// Every event tells at most ONE person, so this returns one recipient or null (nobody).
// Admins only hear about tickets assigned to them (clarification 3). Only agents can be assigned, so
// in practice admins receive no notifications — nothing below ever picks an admin on purpose.
public static class NotificationRecipients
{
    public static (string RecipientId, NotificationType Type, string Message)? For(TicketEvent ticketEvent)
    {
        var ticket = ticketEvent.Ticket;
        var actor = ticketEvent.Actor;
        var customer = ticket.CustomerId;
        var agent = ticket.AssignedAgentId; // for Assigned this is already the NEW agent

        // The "?" after the tuple type means "or null" — like returning an object or null in JS.
        (string RecipientId, NotificationType Type, string Message)? item = ticketEvent.Kind switch
        {
            TicketEventKind.Created or TicketEventKind.Assigned =>
                (agent, NotificationType.Assigned, "A ticket was assigned to you"),

            // The customer comments → tell the agent; staff comments → tell the customer.
            TicketEventKind.Commented when actor.Role == UserRole.Customer =>
                (agent, NotificationType.Commented, $"{actor.Name} commented on a ticket"),
            TicketEventKind.Commented =>
                (customer, NotificationType.Commented, $"{actor.Name} replied to your ticket"),

            TicketEventKind.StatusChanged =>
                (customer, NotificationType.StatusChanged, $"Status changed to {StatusLabel(ticket.Status)}"),

            TicketEventKind.Reopened =>
                (agent, NotificationType.Reopened, $"{actor.Name} re-opened a ticket"),

            // Priority changes and anything new are not announced.
            _ => null,
        };

        // Nobody is notified about their own action (FR-131), e.g. an admin who is also the assigned
        // agent changing the status.
        return item is { } found && found.RecipientId != actor.UserId ? found : null;
    }

    private static string StatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.InProgress => "In Progress",
        TicketStatus.Reopened => "Re-opened",
        _ => status.ToString(),
    };
}
