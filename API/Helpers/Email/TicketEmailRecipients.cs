using API.Models.Enums;
using API.Services.Tickets;

namespace API.Helpers.Email;

// The ticket emails the app can send (contracts/emails.md).
public enum TicketEmailKind
{
    TicketReceived,           // to the customer, after creating a ticket
    TicketAssigned,           // to the agent who now owns the ticket
    TicketStatusChanged,      // to the customer, on In Progress / Resolved / Closed
    TicketReopened,           // to the agent, with the customer's reason
    TicketReopenConfirmation, // to the customer, after they re-open
    TicketReply,              // to the customer, when an agent or admin comments
}

// "Who gets which email" for each ticket event, in one readable table (FR-120–FR-122, clarification 2;
// data-model.md "Who is told about what"). Static and DB-free; TicketEventPublisher loads the users.
public static class TicketEmailRecipients
{
    public static IReadOnlyList<(TicketEmailKind Kind, string RecipientId)> For(TicketEvent ticketEvent)
    {
        var ticket = ticketEvent.Ticket;
        var customer = ticket.CustomerId;
        var agent = ticket.AssignedAgentId; // for Assigned this is already the NEW agent

        // A switch expression picks one list per event kind, like a lookup object in JS.
        List<(TicketEmailKind Kind, string RecipientId)> emails = ticketEvent.Kind switch
        {
            TicketEventKind.Created =>
                [(TicketEmailKind.TicketReceived, customer), (TicketEmailKind.TicketAssigned, agent)],

            TicketEventKind.StatusChanged =>
                [(TicketEmailKind.TicketStatusChanged, customer)],

            TicketEventKind.Reopened =>
                [(TicketEmailKind.TicketReopened, agent), (TicketEmailKind.TicketReopenConfirmation, customer)],

            // Only staff replies are emailed; a customer comment reaches the agent through the bell.
            TicketEventKind.Commented when ticketEvent.Actor.Role != UserRole.Customer =>
                [(TicketEmailKind.TicketReply, customer)],

            TicketEventKind.Assigned =>
                [(TicketEmailKind.TicketAssigned, agent)],

            _ => [],
        };

        // Nobody is emailed about their own action (FR-122) — except the two confirmations, which exist
        // precisely to tell the customer that their own action worked.
        return emails
            .Where(e => e.RecipientId != ticketEvent.Actor.UserId
                || e.Kind is TicketEmailKind.TicketReceived or TicketEmailKind.TicketReopenConfirmation)
            .ToList();
    }
}
