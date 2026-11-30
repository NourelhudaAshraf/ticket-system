using API.DTOs.Tickets;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;
using MongoDB.Driver;

namespace API.Helpers.Tickets;

// The single source of truth for who may see and do what on a ticket (constitution Principle II),
// implementing data-model.md "Ticket lifecycle" and "Who can do what on a ticket". Every ticket
// action checks GetPermissions, and every ticket list or search starts from VisibilityFilter.
// Static and free of database calls (those live in Services/), so the rules are easy to read and
// to unit test; TicketService loads the data and asks these helpers for the answer.
public static class TicketRules
{
    // How long a Resolved ticket waits for the customer: they may re-open it during these days, and
    // after them it closes automatically (US9, FR-162–FR-163).
    public const int ReopenDays = 7;

    // The moves the assigned agent or an admin may make (FR-104): Open → InProgress → Resolved, and
    // Reopened → InProgress. Resolved has no next step here: nobody closes by hand; the background job
    // closes it after ReopenDays (FR-161). Reopened is never a target here either: only the customer
    // re-opens, through CanReopen below (it needs a reason, so it is its own action).
    public static IReadOnlyList<TicketStatus> AllowedNext(TicketStatus status) => status switch
    {
        TicketStatus.Open => [TicketStatus.InProgress],
        TicketStatus.InProgress => [TicketStatus.Resolved],
        TicketStatus.Reopened => [TicketStatus.InProgress],
        _ => [],
    };

    // When a Resolved ticket stops being re-openable and closes automatically: ReopenDays after it was
    // resolved. Null for any other status. Every new Resolve sets ResolvedAt again, so a ticket that is
    // re-opened and resolved again gets a fresh period (FR-166).
    public static DateTime? ReopenUntil(Ticket ticket) =>
        ticket.Status == TicketStatus.Resolved && ticket.ResolvedAt is { } resolvedAt
            ? resolvedAt.AddDays(ReopenDays)
            : null;

    // The customer's move (FR-102, FR-163): their own ticket, while it is Resolved and before its
    // deadline. No limit on how many times. Closed tickets can't be re-opened. `now` is passed in
    // (instead of reading the clock here) so this stays a plain rule that is easy to test.
    public static bool CanReopen(CurrentUserInfo user, Ticket ticket, DateTime now) =>
        user.Role == UserRole.Customer
        && ticket.CustomerId == user.UserId
        && ReopenUntil(ticket) is { } until
        && now < until;

    // 1 = Low … 4 = Urgent. Stored next to the text priority so "sort by priority" sorts by importance.
    public static int PriorityRank(TicketPriority priority) => (int)priority + 1;

    // Resolved and Closed tickets are read-only for conversation until the customer re-opens them;
    // a Reopened ticket can be commented on like an Open one (FR-012, FR-105).
    public static bool CanComment(TicketStatus status) =>
        status is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.Reopened;

    // The MongoDB filter for "tickets this user may see". List and search queries combine their own
    // filters with this one (And), never replace it, so no query can return someone else's ticket.
    public static FilterDefinition<Ticket> VisibilityFilter(CurrentUserInfo user)
    {
        var filter = Builders<Ticket>.Filter;

        return user.Role switch
        {
            UserRole.Customer => filter.Eq(t => t.CustomerId, user.UserId),
            // Their category's tickets plus anything assigned to them (a ticket reassigned to them from
            // another category must still reach them). Without a category: only their own (FR-147).
            UserRole.Agent => user.CategoryId is null
                ? filter.Eq(t => t.AssignedAgentId, user.UserId)
                : filter.Or(
                    filter.Eq(t => t.CategoryId, user.CategoryId),
                    filter.Eq(t => t.AssignedAgentId, user.UserId)),
            UserRole.Admin => filter.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(user), user.Role, "Unknown role."),
        };
    }

    // Same rule as VisibilityFilter, for one ticket already loaded in memory.
    public static bool CanView(CurrentUserInfo user, Ticket ticket) => user.Role switch
    {
        UserRole.Customer => ticket.CustomerId == user.UserId,
        UserRole.Agent => (user.CategoryId is not null && ticket.CategoryId == user.CategoryId)
            || ticket.AssignedAgentId == user.UserId,
        UserRole.Admin => true,
        _ => false,
    };

    // Everything the user may do on this ticket. The server checks these flags before each action,
    // and the same object is sent to the client to decide which buttons to show.
    public static TicketPermissionsDto GetPermissions(CurrentUserInfo user, Ticket ticket, DateTime now)
    {
        if (!CanView(user, ticket))
        {
            return new TicketPermissionsDto(false, false, false, [], false, false, false, null);
        }

        // Agents act only on tickets assigned to them; seeing a ticket through a category is read-only.
        var canManage = user.Role == UserRole.Admin
            || (user.Role == UserRole.Agent && ticket.AssignedAgentId == user.UserId);

        // A customer who can view the ticket owns it, so owners may comment too.
        var canComment = (canManage || user.Role == UserRole.Customer) && CanComment(ticket.Status);

        return new TicketPermissionsDto(
            CanView: true,
            CanComment: canComment,
            CanChangeStatus: canManage,
            AllowedNextStatuses: canManage ? AllowedNext(ticket.Status) : [],
            CanEditPriority: canManage,
            CanReassign: canManage,
            CanReopen: CanReopen(user, ticket, now),
            // Only the customer is waiting on this date; staff see it in the status actions instead.
            ReopenUntil: user.Role == UserRole.Customer ? ReopenUntil(ticket) : null);
    }
}
