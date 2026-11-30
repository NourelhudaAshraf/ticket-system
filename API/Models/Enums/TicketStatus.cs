namespace API.Models.Enums;

// The ticket lifecycle: Open → InProgress → Resolved, one step forward at a time; a Resolved ticket
// closes automatically after 7 days (→ Closed, final). Within those 7 days the customer can re-open
// it (→ Reopened, with a reason), and the agent then continues it: Reopened → InProgress.
// Which moves are allowed is decided in Helpers/Tickets/TicketRules.cs, not here.
// Stored as text ("Reopened"), so adding a value at the end never changes existing documents.
public enum TicketStatus
{
    Open,
    InProgress,
    Resolved,
    Closed,
    Reopened
}
