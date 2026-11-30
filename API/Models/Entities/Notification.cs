using API.Models.Enums;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace API.Models.Entities;

// One bell message for one user, in the "notifications" collection (FR-130, research R20).
// One document per recipient per event, saved BEFORE it is pushed live — so a user who was offline
// still finds it in their bell after signing in.
// TicketTitle and ActorName are copied in, so the bell list needs no extra lookups.
public class Notification
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = string.Empty;

    // The user who sees it. Every query filters by this, so users only ever read their own.
    [BsonRepresentation(BsonType.ObjectId)]
    public string RecipientId { get; set; } = string.Empty;

    // The ticket it links to.
    [BsonRepresentation(BsonType.ObjectId)]
    public string TicketId { get; set; } = string.Empty;

    // Copied when created; ticket titles cannot be edited today, so it does not go stale.
    public string TicketTitle { get; set; } = string.Empty;

    public NotificationType Type { get; set; }

    // A short sentence built by the server, e.g. "Sara replied to your ticket".
    public string Message { get; set; } = string.Empty;

    // Who caused it — never the same person as RecipientId (FR-131).
    [BsonRepresentation(BsonType.ObjectId)]
    public string ActorId { get; set; } = string.Empty;
    public string ActorName { get; set; } = string.Empty;

    // Default false; set by "mark read" and "mark all as read".
    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; }

    // When this notification was emailed (US8). Null until then. Set even if the send failed, so it
    // is never emailed twice (FR-158).
    public DateTime? EmailedAt { get; set; }
}
