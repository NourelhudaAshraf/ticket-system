using API.DTOs.Attachments;
using API.DTOs.Comments;
using API.DTOs.Tickets;
using API.Infrastructure.Storage;
using API.Models.Entities;
using API.Services.Attachments;

namespace API.Helpers.Tickets;

// Turns stored documents into API responses. Kept out of TicketService so the service reads as
// rules and database calls only. Names come from a NameLookup the service has already loaded.
//
// Image URLs are signed here, so they only ever appear in a response built for someone who already
// passed the ticket's view check (FR-114). Signing is pure computation (no network call), so the
// mapper stays DB-free even though it receives the IImageStorage.
public static class TicketMapper
{
    public static TicketSummaryDto ToSummary(Ticket ticket, NameLookup names) =>
        new(
            ticket.Id,
            ticket.Title,
            ticket.Status,
            ticket.Priority,
            ticket.CategoryId,
            names.Category(ticket.CategoryId),
            names.User(ticket.CustomerId).Name,
            ticket.AssignedAgentId,
            names.User(ticket.AssignedAgentId).Name,
            ticket.CreatedAt,
            ticket.UpdatedAt);

    public static TicketDetailDto ToDetail(Ticket ticket, IEnumerable<Comment> comments, NameLookup names,
        TicketPermissionsDto permissions, IImageStorage storage) =>
        new(
            ticket.Id,
            ticket.Title,
            ticket.Status,
            ticket.Priority,
            ticket.CategoryId,
            names.Category(ticket.CategoryId),
            names.User(ticket.CustomerId).Name,
            ticket.AssignedAgentId,
            names.User(ticket.AssignedAgentId).Name,
            ticket.CreatedAt,
            ticket.UpdatedAt,
            ticket.Description,
            ticket.Attachments.Select(a => ToAttachment(a, storage)).ToList(),
            comments.Select(c => ToComment(c, names, storage)).ToList(),
            ticket.ResolvedAt,
            ticket.ClosedAt,
            ticket.ReopenedAt,
            permissions);

    public static CommentDto ToComment(Comment comment, NameLookup names, IImageStorage storage)
    {
        var author = names.User(comment.AuthorId);
        return new CommentDto(comment.Id, comment.AuthorId, author.Name, author.Role, comment.Body,
            comment.IsReopenReason, comment.Attachments.Select(a => ToAttachment(a, storage)).ToList(),
            comment.CreatedAt);
    }

    private static AttachmentDto ToAttachment(Attachment attachment, IImageStorage storage) =>
        new(
            attachment.FileName,
            attachment.ContentType,
            attachment.SizeBytes,
            attachment.Width,
            attachment.Height,
            storage.GetUrl(attachment.PublicId),
            storage.GetThumbnailUrl(attachment.PublicId));
}
