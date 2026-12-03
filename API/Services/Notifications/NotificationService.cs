using API.Controllers.Hubs;
using API.DTOs.Notifications;
using API.Infrastructure.Data;
using API.Infrastructure.Settings;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;
using API.Services.Email;
using API.Services.Tickets;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Services.Notifications;

// Bell notifications: create (save, then push live), list, count, and mark as read (research R20).
// Saving first means nothing is lost when the user is offline or a push fails — the bell reads the
// database the next time it loads. Every query filters by the caller's id, so users only ever touch
// their own notifications (constitution Principle II).
// It also emails notifications nobody read within the delay (US8), called by the background job.
public class NotificationService(
    MongoDbContext db,
    IHubContext<NotificationHub> hub,
    EmailService emailService,
    IOptions<AppOptions> options,
    TimeProvider time,
    ILogger<NotificationService> logger)
{
    // IHubContext lets code OUTSIDE the hub push messages — like calling io.to(room).emit() from an
    // Express route handler instead of from inside the socket.io connection callback.

    // Saves one bell message, then pushes it to every open tab of the recipient.
    public async Task CreateAsync(TicketEvent ticketEvent, string recipientId, NotificationType type, string message)
    {
        var notification = new Notification
        {
            RecipientId = recipientId,
            TicketId = ticketEvent.Ticket.Id,
            TicketTitle = ticketEvent.Ticket.Title,
            Type = type,
            Message = message,
            ActorId = ticketEvent.Actor.UserId,
            ActorName = ticketEvent.Actor.Name,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };

        // Saved first; the driver fills in notification.Id.
        await db.Notifications.InsertOneAsync(notification);

        try
        {
            var unreadCount = await CountUnreadAsync(recipientId, CancellationToken.None);
            // Push to every open tab of the recipient. The bell component subscribes to "notificationCreated"
            await hub.Clients.User(recipientId)
                .SendAsync("notificationCreated", new { notification = ToDto(notification), unreadCount });
        }
        catch (Exception ex)
        {
            // Already saved, so the user will still see it next time the bell loads.
            logger.LogWarning(ex, "Could not push notification {NotificationId} to user {UserId}",
                notification.Id, recipientId);
        }
    }

    // GET /notifications — newest first. pageSize is kept within 1–100 like every list endpoint.
    public async Task<NotificationPageDto> ListAsync(string userId, int page, int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var filter = Builders<Notification>.Filter.Eq(n => n.RecipientId, userId);

        var totalCount = await db.Notifications.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var items = await db.Notifications
            .Find(filter)
            .SortByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Limit(pageSize)
            .ToListAsync(cancellationToken);
        var unreadCount = await CountUnreadAsync(userId, cancellationToken);

        return new NotificationPageDto(items.Select(ToDto).ToList(), page, pageSize, totalCount, unreadCount);
    }

    public async Task<UnreadCountDto> GetUnreadCountAsync(string userId, CancellationToken cancellationToken = default) =>
        new(await CountUnreadAsync(userId, cancellationToken));

    // Marks one notification read. Someone else's id answers 404, like a missing one.
    public async Task<UnreadCountDto> MarkReadAsync(string userId, string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw AppException.NotFound();
        }

        var result = await db.Notifications.UpdateOneAsync(
            n => n.Id == id && n.RecipientId == userId,
            Builders<Notification>.Update.Set(n => n.IsRead, true),
            cancellationToken: cancellationToken);

        if (result.MatchedCount == 0)
        {
            throw AppException.NotFound();
        }

        return await PushUnreadCountAsync(userId, cancellationToken);
    }

    public async Task<UnreadCountDto> MarkAllReadAsync(string userId, CancellationToken cancellationToken = default)
    {
        await db.Notifications.UpdateManyAsync(
            n => n.RecipientId == userId && !n.IsRead,
            Builders<Notification>.Update.Set(n => n.IsRead, true),
            cancellationToken: cancellationToken);

        return await PushUnreadCountAsync(userId, cancellationToken);
    }

    // US8 (FR-156–FR-159): emails every user who has a notification unread for EmailDelayMinutes.
    // Each of them gets ONE email with all their unread, not yet emailed notifications — the newer ones
    // too, so they don't get a second email a few minutes later. Called by
    // Hangfire every hour (Infrastructure/Background/HangfireJobs.cs). Returns how many emails were sent.
    public async Task<int> SendDueEmailsAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var due = now.AddMinutes(-options.Value.EmailDelayMinutes);
        var f = Builders<Notification>.Filter;
        var waiting = f.And(f.Eq(n => n.IsRead, false), f.Eq(n => n.EmailedAt, null));

        // Who has at least one notification older than the delay? (like SELECT DISTINCT recipientId)
        var recipientIds = await (await db.Notifications.DistinctAsync(
                n => n.RecipientId,
                f.And(waiting, f.Lte(n => n.CreatedAt, due)),
                cancellationToken: cancellationToken))
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var recipientId in recipientIds)
        {
            // Only the fields an email needs; password and token hashes are never loaded.
            var user = await db.Users
                .Find(u => u.Id == recipientId)
                .Project(u => new User { Id = u.Id, Name = u.Name, Email = u.Email })
                .FirstOrDefaultAsync(cancellationToken);

            var items = await db.Notifications
                .Find(f.And(waiting, f.Eq(n => n.RecipientId, recipientId)))
                .SortBy(n => n.CreatedAt)
                .ToListAsync(cancellationToken);

            if (user is not null && items.Count > 0)
            {
                // EmailService logs and swallows send failures (no retries, FR-159).
                await emailService.SendUpdatesEmailAsync(user, items);
                sent++;
                logger.LogInformation("Emailed {Count} unread updates to user {UserId}", items.Count, recipientId);
            }

            // Marked even when the user is missing or the send failed, so nothing is emailed twice (FR-158).
            var ids = items.Select(n => n.Id).ToList();
            await db.Notifications.UpdateManyAsync(
                f.In(n => n.Id, ids),
                Builders<Notification>.Update.Set(n => n.EmailedAt, now),
                cancellationToken: cancellationToken);
        }

        return sent;
    }

    // After marking read, tell the user's other open tabs the new count, so every bell agrees.
    private async Task<UnreadCountDto> PushUnreadCountAsync(string userId, CancellationToken cancellationToken)
    {
        var unreadCount = await CountUnreadAsync(userId, cancellationToken);

        try
        {
            await hub.Clients.User(userId).SendAsync("unreadCountChanged", new { unreadCount }, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not push unread count to user {UserId}", userId);
        }

        return new UnreadCountDto(unreadCount);
    }

    private Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken) =>
        db.Notifications.CountDocumentsAsync(n => n.RecipientId == userId && !n.IsRead,
            cancellationToken: cancellationToken);

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.TicketId, n.TicketTitle, n.Type, n.Message, n.ActorName, n.IsRead, n.CreatedAt);
}
