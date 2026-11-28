namespace API.Models.Enums;

// The ticket lifecycle: Open → InProgress → Resolved → Closed, one step forward at a time.
// The customer can re-open a Resolved or Closed ticket (→ Reopened, with a reason), and the agent
// then continues it: Reopened → InProgress.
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
