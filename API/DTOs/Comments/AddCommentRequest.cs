using System.ComponentModel.DataAnnotations;

namespace API.DTOs.Comments;

// Form fields for POST /tickets/{id}/comments. The request is multipart/form-data (text + image
// files), so this arrives as form fields, not JSON; the images come in a separate "images" part.
// Body is optional here because a comment may be only images: the rule "text or at least one image"
// is checked in TicketService, which is the only place that sees both.
public record AddCommentRequest(
    [StringLength(5000, ErrorMessage = "Messages can be up to 5,000 characters.")] string? Body);
