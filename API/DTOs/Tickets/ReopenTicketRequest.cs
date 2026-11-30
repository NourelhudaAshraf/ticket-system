using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Tickets;

// Form fields for POST /tickets/{id}/reopen. It arrives as multipart form data ([FromForm]) rather than
// JSON, so images can be sent in the same request (added with US3). The length rule here is checked
// automatically; TicketService also checks the length after trimming spaces.
public record ReopenTicketRequest(
    [Required(ErrorMessage = "Tell us why you are re-opening the ticket.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "The reason must be 10–2,000 characters.")]
    string Reason);
