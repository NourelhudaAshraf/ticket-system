using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;

namespace API.Services.Tickets;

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
