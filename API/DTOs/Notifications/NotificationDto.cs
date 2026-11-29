using API.Models.Enums;

namespace API.DTOs.Notifications;

// One bell message as the client sees it. The same shape is used by GET /notifications and by the
// hub's "notificationCreated" event (contracts/rest-api.md, contracts/realtime-hub.md).
public record NotificationDto(
    string Id,
    string TicketId,
    string TicketTitle,
    NotificationType Type,
    string Message,
    string ActorName,
    bool IsRead,
    DateTime CreatedAt);
