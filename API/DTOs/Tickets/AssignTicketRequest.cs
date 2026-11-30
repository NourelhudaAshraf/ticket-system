using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Tickets;

// JSON body for POST /tickets/{id}/assign: the new agent. The ticket's category becomes that agent's
// category (FR-150), so the ticket moves to the area it really belongs to.
public record AssignTicketRequest(
    [Required] string AgentId);
