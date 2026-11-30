using System.ComponentModel.DataAnnotations;
using API.Models.Enums;

namespace API.DTOs.Tickets;

// Form fields for POST /tickets (multipart/form-data, so 0–5 screenshots can come in the same
// request as an "images" part). [ApiController] checks the attributes and answers 400 on its own.
public record CreateTicketRequest(
    [Required, StringLength(150, MinimumLength = 1)] string Title,
    [Required, StringLength(5000, MinimumLength = 1)] string Description,
    // Must exist and not be deleted; checked in TicketService.
    [Required] string CategoryId,
    // Optional; left out = Medium.
    TicketPriority Priority = TicketPriority.Medium);
