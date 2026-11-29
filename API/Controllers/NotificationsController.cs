using System.ComponentModel.DataAnnotations;
using API.Controllers.Infrastructure;
using API.DTOs.Notifications;
using API.Services.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// The bell's REST endpoints under /api/v1/notifications (contracts/rest-api.md). Thin on purpose:
// each action passes the signed-in user's id to NotificationService, which only ever touches that
// user's notifications. Any signed-in user may call these (fallback policy).
[ApiController]
[Route("api/v1/notifications")]
public class NotificationsController(NotificationService notificationService) : ControllerBase
{
    // GET /api/v1/notifications?page=1&pageSize=20 — newest first, plus the unread count.
    // [Range] answers 400 for page=0 or pageSize=500, like the other list endpoints.
    [HttpGet]
    public async Task<ActionResult<NotificationPageDto>> List(
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        return Ok(await notificationService.ListAsync(User.ToCurrentUser().UserId, page, pageSize, cancellationToken));
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadCountDto>> UnreadCount(CancellationToken cancellationToken)
    {
        return Ok(await notificationService.GetUnreadCountAsync(User.ToCurrentUser().UserId, cancellationToken));
    }

    // 404 if the id is not one of the caller's notifications.
    [HttpPost("{id}/read")]
    public async Task<ActionResult<UnreadCountDto>> MarkRead(string id, CancellationToken cancellationToken)
    {
        return Ok(await notificationService.MarkReadAsync(User.ToCurrentUser().UserId, id, cancellationToken));
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<UnreadCountDto>> MarkAllRead(CancellationToken cancellationToken)
    {
        return Ok(await notificationService.MarkAllReadAsync(User.ToCurrentUser().UserId, cancellationToken));
    }
}
