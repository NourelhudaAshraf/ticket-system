using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;

namespace API.Services.Tickets;

// What just happened to a ticket. TicketService creates one after each successful save and hands it
// to TicketEventPublisher, which decides who gets emails and notifications (research R25).
// Not stored in the database — it only lives for the rest of the request.
public enum TicketEventKind
{
    Created,
    StatusChanged,
    Reopened,
    Commented,
    Assigned,
    PriorityChanged,
}

// A record is a small immutable data class (like a frozen JS object with a fixed shape); two records
// with the same values are equal. Parameters with "= null" are optional when creating one.
//   Ticket         — the ticket as saved after the change.
//   Actor          — who made the change (never notified about their own action).
//   Text           — the comment body (Commented) or the re-open reason (Reopened).
//   PreviousStatus — the status before the change (StatusChanged only).
public record TicketEvent(
    TicketEventKind Kind,
    Ticket Ticket,
    CurrentUserInfo Actor,
    string? Text = null,
    TicketStatus? PreviousStatus = null);
