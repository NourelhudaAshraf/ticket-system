namespace API.Models.Enums;

// What just happened to a ticket. TicketService creates a TicketEvent with one of these after each
// successful save and hands it to TicketEventPublisher, which decides who gets emails and notifications
// (research R25). Not stored in the database — it only lives for the rest of the request.
public enum TicketEventKind
{
    Created,
    StatusChanged,
    Reopened,
    Commented,
    Assigned,
    PriorityChanged,
}
