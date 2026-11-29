namespace API.DTOs.Notifications;

// GET /notifications: one page of the caller's notifications (newest first) plus their unread count,
// so the bell can show both from a single request. Same paging fields as PagedResult.
public record NotificationPageDto(
    IReadOnlyList<NotificationDto> Items,
    int Page,
    int PageSize,
    long TotalCount,
    long UnreadCount);
