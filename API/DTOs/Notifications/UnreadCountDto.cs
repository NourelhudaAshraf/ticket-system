namespace API.DTOs.Notifications;

// { "unreadCount": 3 } — the answer of unread-count, mark-read, and read-all.
public record UnreadCountDto(long UnreadCount);
