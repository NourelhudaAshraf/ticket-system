using API.Controllers.Infrastructure;
using API.Services.Tickets;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace API.Controllers.Hubs;

// The live channel at /hubs/notifications (contracts/realtime-hub.md). A SignalR hub is a long-lived
// connection where both sides can call each other's methods — like a socket.io server, where groups
// work like rooms. It is part of the thin HTTP layer (like a controller), so its one rule comes from
// TicketService.
//
// [Authorize] = signed-in users only; the same ts_auth cookie is sent when the browser connects.
// The server talks to users in two ways:
//   - Clients.User(userId): every open tab of that user. SignalR takes the user id from the
//     NameIdentifier claim that sign-in puts in the cookie, so nothing else needs configuring.
//   - Clients.Group(TicketGroup(id)): everyone currently looking at that ticket.
[Authorize]
public class NotificationHub(TicketService ticketService) : Hub
{
    public static string TicketGroup(string ticketId) => $"ticket:{ticketId}";

    // Called by the ticket page when it opens. Only users who may see the ticket join its group
    // (FR-136); for anyone else the answer is false, without saying whether the ticket exists.
    public async Task<bool> JoinTicket(string ticketId)
    {
        if (!await ticketService.CanViewAsync(Context.User!.ToCurrentUser(), ticketId, Context.ConnectionAborted))
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, TicketGroup(ticketId));
        return true;
    }

    // Called when the page closes. Harmless if never joined; groups are also left on disconnect.
    public Task LeaveTicket(string ticketId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, TicketGroup(ticketId));
}
