using API.DTOs.Comments;
using API.DTOs.Common;
using API.DTOs.Tickets;
using API.Helpers.Tickets;
using API.Infrastructure.Data;
using API.Infrastructure.Storage;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Attachments;
using API.Services.Common;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Services.Tickets;

// Ticket use cases: create, read, list, comment, status, priority, reassign. Holds the database calls; who may do what
// comes from TicketRules, and the response shapes from TicketMapper. After each successful change it tells the
// publisher what happened, which sends the emails and notifications (research R25).
//
// Posts with images (new ticket, comment, re-open reason) are all-or-nothing (FR-116): the images are
// stored first, and if the database save then fails they are deleted again.
public class TicketService(
    MongoDbContext db,
    TimeProvider time,
    TicketEventPublisher publisher,
    AttachmentService attachments,
    IImageStorage storage,
    ILogger<TicketService> logger)
{
    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    // Every image of a ticket (description and comments) lives in this Cloudinary folder.
    private static string ImageFolder(string ticketId) => $"tickets/{ticketId}";

    // A verified customer opens a ticket. It is assigned to the category's default agent right away
    // (FR-017), so every ticket always has an agent.
    public async Task<TicketDetailDto> CreateAsync(CurrentUserInfo user, CreateTicketRequest request,
        IReadOnlyList<IFormFile> images, CancellationToken cancellationToken = default)
    {
        if (user.Role != UserRole.Customer)
        {
            throw AppException.Forbidden();
        }

        // The cookie does not say whether the email is verified (it can change after sign-in), so read it.
        var customer = await db.Users.Find(u => u.Id == user.UserId).FirstOrDefaultAsync(cancellationToken);
        if (customer is not { EmailVerified: true })
        {
            throw AppException.EmailNotVerified();
        }

        var category = ObjectId.TryParse(request.CategoryId, out _)
            ? await db.Categories.Find(c => c.Id == request.CategoryId && !c.IsDeleted).FirstOrDefaultAsync(cancellationToken)
            : null;
        if (category is null)
        {
            throw AppException.CategoryDeleted();
        }

        // The id is made here instead of by MongoDB, so the images' folder is known before the
        // ticket is saved (research R21).
        var ticketId = ObjectId.GenerateNewId().ToString();
        var saved = await attachments.SaveAsync(images, ImageFolder(ticketId), user.UserId, cancellationToken);

        var now = UtcNow;
        var ticket = new Ticket
        {
            Id = ticketId,
            Attachments = saved,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            CategoryId = category.Id,
            Priority = request.Priority,
            PriorityRank = TicketRules.PriorityRank(request.Priority),
            Status = TicketStatus.Open,
            CustomerId = user.UserId,
            AssignedAgentId = category.DefaultAgentId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await InsertOrUndoImagesAsync(
            () => db.Tickets.InsertOneAsync(ticket, cancellationToken: cancellationToken), saved);

        logger.LogInformation("Ticket {TicketId} created by {UserId} with {ImageCount} images, assigned to {AgentId}",
            ticket.Id, user.UserId, saved.Count, ticket.AssignedAgentId);

        await publisher.PublishAsync(new TicketEvent(TicketEventKind.Created, ticket, user));

        var names = await LoadNamesAsync([ticket], [], cancellationToken);
        return TicketMapper.ToDetail(ticket, [], names, TicketRules.GetPermissions(user, ticket, UtcNow), storage);
    }

    // One ticket with its conversation. A ticket the user may not see gets 404, not 403,
    // so nobody can find out which ticket ids exist.
    public async Task<TicketDetailDto> GetDetailAsync(CurrentUserInfo user, string id,
        CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);
        return await BuildDetailAsync(user, ticket, cancellationToken);
    }

    // Moves the ticket one step: Open → InProgress → Resolved, or Reopened → InProgress (FR-104). Only the assigned
    // agent or an admin may do it; any other step answers 422 with the allowed next status.
    public async Task<TicketDetailDto> ChangeStatusAsync(CurrentUserInfo user, string id, ChangeStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);
        var permissions = TicketRules.GetPermissions(user, ticket, UtcNow);

        if (!permissions.CanChangeStatus)
        {
            throw AppException.Forbidden();
        }

        var status = request.Status!.Value; // [Required] already rejected a missing value
        if (!permissions.AllowedNextStatuses.Contains(status))
        {
            throw AppException.InvalidTransition(permissions.AllowedNextStatuses);
        }

        // Each Resolve sets ResolvedAt again, so the 7 days start over after a re-open (FR-166).
        // Closed is never set here: only AutoCloseExpiredAsync closes tickets (FR-161).
        var update = Builders<Ticket>.Update.Set(t => t.Status, status);
        if (status == TicketStatus.Resolved)
        {
            update = update.Set(t => t.ResolvedAt, UtcNow);
        }

        var updated = await UpdateTicketAsync(ticket.Id, update, cancellationToken);
        logger.LogInformation("Ticket {TicketId} status {From} → {To} by {UserId}",
            ticket.Id, ticket.Status, status, user.UserId);

        // `ticket` is the copy loaded before the update, so its Status is the old one.
        await publisher.PublishAsync(
            new TicketEvent(TicketEventKind.StatusChanged, updated, user, PreviousStatus: ticket.Status));

        return await BuildDetailAsync(user, updated, cancellationToken);
    }

    // FR-162: closes every Resolved ticket whose 7 days have passed. Called every minute by the
    // background job (Infrastructure/Background/TicketBackgroundJob.cs); nobody closes tickets by hand.
    // Each ticket is closed with the same "Resolved and expired" filter, so a customer re-opening it at
    // that very moment and this close can't both succeed. The customer is told like any status change,
    // with CurrentUserInfo.System as the actor. Returns how many tickets were closed (for the log).
    public async Task<int> AutoCloseExpiredAsync(CancellationToken cancellationToken = default)
    {
        var now = UtcNow;
        var f = Builders<Ticket>.Filter;
        var expired = f.And(
            f.Eq(t => t.Status, TicketStatus.Resolved),
            f.Lte(t => t.ResolvedAt, now.AddDays(-TicketRules.ReopenDays)));

        var ids = await db.Tickets.Find(expired).Project(t => t.Id).ToListAsync(cancellationToken);

        var closed = 0;
        foreach (var id in ids)
        {
            var updated = await db.Tickets.FindOneAndUpdateAsync(
                f.And(f.Eq(t => t.Id, id), expired),
                Builders<Ticket>.Update
                    .Set(t => t.Status, TicketStatus.Closed)
                    .Set(t => t.ClosedAt, now)
                    .Set(t => t.UpdatedAt, now),
                new FindOneAndUpdateOptions<Ticket> { ReturnDocument = ReturnDocument.After },
                cancellationToken);

            if (updated is null)
            {
                continue; // re-opened at the last moment
            }

            closed++;
            logger.LogInformation("Ticket {TicketId} closed automatically after {Days} days", id, TicketRules.ReopenDays);
            await publisher.PublishAsync(new TicketEvent(TicketEventKind.StatusChanged, updated,
                CurrentUserInfo.System, PreviousStatus: TicketStatus.Resolved));
        }

        return closed;
    }

    // Whether this user may see the ticket — the same rule as GET /tickets/{id}, without loading the
    // ticket itself. The live hub asks this before letting a browser listen to a ticket's updates (FR-136).
    public async Task<bool> CanViewAsync(CurrentUserInfo user, string ticketId, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(ticketId, out _))
        {
            return false;
        }

        var filter = Builders<Ticket>.Filter.And(
            Builders<Ticket>.Filter.Eq(t => t.Id, ticketId),
            TicketRules.VisibilityFilter(user));

        return await db.Tickets.Find(filter).AnyAsync(cancellationToken);
    }

    // FR-102–FR-105, FR-163: the customer re-opens their Resolved ticket, within its 7 days, with a
    // reason. The reason is saved as a comment FIRST, then the status changes — so a failure in between
    // never leaves a Re-opened ticket without a reason; the customer just sees their reason and can try
    // again (R18).
    public async Task<TicketDetailDto> ReopenAsync(CurrentUserInfo user, string id, ReopenTicketRequest request,
        IReadOnlyList<IFormFile> images, CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);

        if (!TicketRules.CanReopen(user, ticket, UtcNow))
        {
            // Anyone but the ticket's customer (an agent, an admin) may not re-open at all (403).
            var ownsTicket = user.Role == UserRole.Customer && ticket.CustomerId == user.UserId;
            if (!ownsTicket)
            {
                throw AppException.Forbidden();
            }

            // Their own ticket: Closed or past its 7 days → too late (FR-163); any other status
            // (e.g. still Open, or already re-opened) → not a valid move.
            throw ticket.Status is TicketStatus.Closed or TicketStatus.Resolved
                ? AppException.ReopenPeriodEnded()
                : AppException.InvalidTransition([]);
        }

        // [StringLength] counted spaces too; "          x" must not pass as 10 characters.
        var reason = request.Reason.Trim();
        if (reason.Length < 10)
        {
            throw AppException.Validation("reason", "Tell us why you are re-opening the ticket (at least 10 characters).");
        }

        var saved = await attachments.SaveAsync(images, ImageFolder(ticket.Id), user.UserId, cancellationToken);

        var now = UtcNow;
        var comment = new Comment
        {
            TicketId = ticket.Id,
            AuthorId = user.UserId,
            Body = reason,
            IsReopenReason = true,
            Attachments = saved,
            CreatedAt = now,
        };
        await InsertOrUndoImagesAsync(
            () => db.Comments.InsertOneAsync(comment, cancellationToken: cancellationToken), saved);

        // The filter also requires "Resolved and still within its 7 days", so if two re-opens arrive at
        // the same moment only the first one matches, and a re-open racing the automatic close at the
        // deadline can't win after the ticket was closed (FR-163).
        var f = Builders<Ticket>.Filter;
        var updated = await db.Tickets.FindOneAndUpdateAsync(
            f.And(
                f.Eq(t => t.Id, ticket.Id),
                f.Eq(t => t.Status, TicketStatus.Resolved),
                f.Gt(t => t.ResolvedAt, now.AddDays(-TicketRules.ReopenDays))),
            Builders<Ticket>.Update
                .Set(t => t.Status, TicketStatus.Reopened)
                .Set(t => t.ReopenedAt, now)
                .Set(t => t.UpdatedAt, now),
            new FindOneAndUpdateOptions<Ticket> { ReturnDocument = ReturnDocument.After },
            cancellationToken);

        if (updated is null)
        {
            // Someone re-opened it first, or its 7 days ran out meanwhile (closed already, or about to
            // be): remove our reason (and its images) so nothing is left orphaned, then say which.
            await db.Comments.DeleteOneAsync(c => c.Id == comment.Id, CancellationToken.None);
            await attachments.DeleteAsync(saved);
            var current = await db.Tickets.Find(t => t.Id == ticket.Id)
                .Project(t => t.Status)
                .FirstOrDefaultAsync(CancellationToken.None);
            throw current is TicketStatus.Closed or TicketStatus.Resolved
                ? AppException.ReopenPeriodEnded()
                : AppException.InvalidTransition([]);
        }

        logger.LogInformation("Ticket {TicketId} re-opened by {UserId}", ticket.Id, user.UserId);

        await publisher.PublishAsync(new TicketEvent(TicketEventKind.Reopened, updated, user, Text: reason));

        return await BuildDetailAsync(user, updated, cancellationToken);
    }

    // FR-019: the assigned agent or an admin may change the priority.
    public async Task<TicketDetailDto> UpdatePriorityAsync(CurrentUserInfo user, string id,
        UpdatePriorityRequest request, CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);

        if (!TicketRules.GetPermissions(user, ticket, UtcNow).CanEditPriority)
        {
            throw AppException.Forbidden();
        }

        var priority = request.Priority!.Value;
        var updated = await UpdateTicketAsync(
            ticket.Id,
            Builders<Ticket>.Update
                .Set(t => t.Priority, priority)
                .Set(t => t.PriorityRank, TicketRules.PriorityRank(priority)),
            cancellationToken);

        await publisher.PublishAsync(new TicketEvent(TicketEventKind.PriorityChanged, updated, user));

        return await BuildDetailAsync(user, updated, cancellationToken);
    }

    // FR-016: hand the ticket to another agent. The new category must be one the new agent belongs
    // to, and the ticket's category follows — so a ticket filed under the wrong area moves to the
    // right one. The caller may lose access afterwards (Permissions.CanView = false in the answer).
    public async Task<TicketDetailDto> AssignAsync(CurrentUserInfo user, string id, AssignTicketRequest request,
        CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);

        if (!TicketRules.GetPermissions(user, ticket, UtcNow).CanReassign)
        {
            throw AppException.Forbidden();
        }

        // The new agent's category decides the ticket's category (FR-150). An agent with no
        // category, or whose category was deleted, cannot take tickets.
        var agentCategoryId = ObjectId.TryParse(request.AgentId, out _)
            ? await db.Users
                .Find(u => u.Id == request.AgentId && u.Role == UserRole.Agent && u.CategoryId != null)
                .Project(u => u.CategoryId)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        var categoryActive = agentCategoryId is not null
            && await db.Categories.Find(c => c.Id == agentCategoryId && !c.IsDeleted).AnyAsync(cancellationToken);
        if (!categoryActive)
        {
            throw AppException.AgentNotEligible();
        }

        var updated = await UpdateTicketAsync(
            ticket.Id,
            Builders<Ticket>.Update
                .Set(t => t.AssignedAgentId, request.AgentId)
                .Set(t => t.CategoryId, agentCategoryId),
            cancellationToken);

        logger.LogInformation("Ticket {TicketId} reassigned to {AgentId} in category {CategoryId} by {UserId}",
            ticket.Id, request.AgentId, agentCategoryId, user.UserId);

        // Moving the ticket to another category but keeping the same agent is not a new assignment,
        // so nobody needs to be told.
        if (request.AgentId != ticket.AssignedAgentId)
        {
            await publisher.PublishAsync(new TicketEvent(TicketEventKind.Assigned, updated, user));
        }

        return await BuildDetailAsync(user, updated, cancellationToken);
    }

    // A page of tickets. Every query starts from TicketRules.VisibilityFilter and only adds to it,
    // so no filter combination can return another customer's ticket.
    public async Task<PagedResult<TicketSummaryDto>> ListAsync(CurrentUserInfo user, TicketListQuery query,
        CancellationToken cancellationToken = default)
    {
        var f = Builders<Ticket>.Filter;
        var filters = new List<FilterDefinition<Ticket>>
        {
            TicketRules.VisibilityFilter(user),
            ScopeFilter(user, query),
        };

        if (query.Status.Count > 0)
        {
            filters.Add(f.In(t => t.Status, query.Status));
        }

        if (query.Priority.Count > 0)
        {
            filters.Add(f.In(t => t.Priority, query.Priority));
        }

        if (query.CreatedFrom is { } from)
        {
            filters.Add(f.Gte(t => t.CreatedAt, AsUtc(from)));
        }

        // A date with no time means "that whole day", so the upper bound is the start of the next day.
        if (query.CreatedTo is { } to)
        {
            var end = to.TimeOfDay == TimeSpan.Zero ? AsUtc(to).AddDays(1) : AsUtc(to).AddTicks(1);
            filters.Add(f.Lt(t => t.CreatedAt, end));
        }

        var q = query.Q?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            var contains = new BsonRegularExpression(System.Text.RegularExpressions.Regex.Escape(q), "i");
            filters.Add(q.Length == 24 && ObjectId.TryParse(q, out _)
                ? f.Eq(t => t.Id, q)
                : f.Or(f.Regex(t => t.Title, contains), f.Regex(t => t.Description, contains)));
        }

        var filter = f.And(filters);

        var s = Builders<Ticket>.Sort;
        var ascending = query.Dir == "asc";
        // Priority is stored as text, so sort by the numeric rank. Id breaks ties so pages never overlap.
        SortDefinition<Ticket> sort = query.Sort switch
        {
            "updatedAt" => ascending ? s.Ascending(t => t.UpdatedAt) : s.Descending(t => t.UpdatedAt),
            "priority" => ascending ? s.Ascending(t => t.PriorityRank) : s.Descending(t => t.PriorityRank),
            _ => ascending ? s.Ascending(t => t.CreatedAt) : s.Descending(t => t.CreatedAt),
        };
        sort = ascending ? s.Combine(sort, s.Ascending(t => t.Id)) : s.Combine(sort, s.Descending(t => t.Id));

        var totalCount = await db.Tickets.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var tickets = await db.Tickets
            .Find(filter)
            .Sort(sort)
            .Skip((query.Page - 1) * query.PageSize)
            .Limit(query.PageSize)
            .ToListAsync(cancellationToken);

        var names = await LoadNamesAsync(tickets, [], cancellationToken);
        var items = tickets.Select(t => TicketMapper.ToSummary(t, names)).ToList();

        return new PagedResult<TicketSummaryDto>(items, query.Page, query.PageSize, totalCount);
    }

    // Adds a message to the conversation: text, images, or both (FR-115). Resolved and Closed tickets
    // are read-only until re-opened.
    public async Task<CommentDto> AddCommentAsync(CurrentUserInfo user, string id, AddCommentRequest request,
        IReadOnlyList<IFormFile> images, CancellationToken cancellationToken = default)
    {
        var ticket = await FindVisibleAsync(user, id, cancellationToken);

        if (!TicketRules.CanComment(ticket.Status))
        {
            throw AppException.TicketReadOnly();
        }

        // e.g. an agent who sees the ticket through a category but is not assigned to it.
        if (!TicketRules.GetPermissions(user, ticket, UtcNow).CanComment)
        {
            throw AppException.Forbidden();
        }

        // Only this method sees both the text and the files, so the "one or the other" rule lives here.
        if (string.IsNullOrWhiteSpace(request.Body) && images.Count == 0)
        {
            throw AppException.Validation("body", "Write a message or attach an image.");
        }

        var saved = await attachments.SaveAsync(images, ImageFolder(ticket.Id), user.UserId, cancellationToken);

        var now = UtcNow;
        var comment = new Comment
        {
            TicketId = ticket.Id,
            AuthorId = user.UserId,
            Body = request.Body?.Trim() ?? "",
            Attachments = saved,
            CreatedAt = now,
        };

        await InsertOrUndoImagesAsync(
            () => db.Comments.InsertOneAsync(comment, cancellationToken: cancellationToken), saved);

        // A new message counts as activity, so the ticket moves up in "recently updated" lists.
        await db.Tickets.UpdateOneAsync(
            t => t.Id == ticket.Id,
            Builders<Ticket>.Update.Set(t => t.UpdatedAt, now),
            cancellationToken: cancellationToken);

        await publisher.PublishAsync(new TicketEvent(TicketEventKind.Commented, ticket, user, Text: comment.Body));

        var names = await LoadNamesAsync([], [comment], cancellationToken);
        return TicketMapper.ToComment(comment, names, storage);
    }

    // Saves a post that carries already-stored images. If the save fails, the images are deleted
    // again before the error goes on, so storage never keeps images that belong to nothing (FR-116).
    private async Task InsertOrUndoImagesAsync(Func<Task> insert, List<Attachment> saved)
    {
        try
        {
            await insert();
        }
        catch
        {
            await attachments.DeleteAsync(saved);
            throw; // the original error, unchanged — the exception handler still answers 500
        }
    }

    // Every ticket change goes through here: one update by id that also bumps UpdatedAt, returning the
    // ticket as saved. No version check — if two people save at once, the last save wins.
    private async Task<Ticket> UpdateTicketAsync(string id, UpdateDefinition<Ticket> update,
        CancellationToken cancellationToken)
    {
        return await db.Tickets.FindOneAndUpdateAsync(
                t => t.Id == id,
                update.Set(t => t.UpdatedAt, UtcNow),
                new FindOneAndUpdateOptions<Ticket> { ReturnDocument = ReturnDocument.After },
                cancellationToken)
            ?? throw AppException.NotFound();
    }

    // The detail response: the ticket, its conversation oldest first, names, and what this user may do.
    private async Task<TicketDetailDto> BuildDetailAsync(CurrentUserInfo user, Ticket ticket,
        CancellationToken cancellationToken)
    {
        var comments = await db.Comments
            .Find(c => c.TicketId == ticket.Id)
            .SortBy(c => c.CreatedAt)
            .ToListAsync(cancellationToken);

        var names = await LoadNamesAsync([ticket], comments, cancellationToken);
        return TicketMapper.ToDetail(ticket, comments, names, TicketRules.GetPermissions(user, ticket, UtcNow), storage);
    }

    // The ticket if it exists AND the user may see it; otherwise 404 either way.
    private async Task<Ticket> FindVisibleAsync(CurrentUserInfo user, string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw AppException.NotFound();
        }

        var filter = Builders<Ticket>.Filter.And(
            Builders<Ticket>.Filter.Eq(t => t.Id, id),
            TicketRules.VisibilityFilter(user));

        return await db.Tickets.Find(filter).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound();
    }

    // Like Mongoose's populate: collect every user and category id the tickets and comments refer to,
    // then load them with one query per collection instead of one query per row.
    private async Task<NameLookup> LoadNamesAsync(IReadOnlyCollection<Ticket> tickets,
        IReadOnlyCollection<Comment> comments, CancellationToken cancellationToken)
    {
        var userIds = tickets
            .SelectMany(t => new[] { t.CustomerId, t.AssignedAgentId })
            .Concat(comments.Select(c => c.AuthorId))
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct()
            .ToList();
        var categoryIds = tickets.Select(t => t.CategoryId).Distinct().ToList();

        // Only the fields we need, so password and token hashes are never read.
        var users = userIds.Count == 0
            ? []
            : await db.Users
                .Find(Builders<User>.Filter.In(u => u.Id, userIds))
                .Project(u => new { u.Id, u.Name, u.Role })
                .ToListAsync(cancellationToken);

        // Deleted categories are included on purpose: old tickets still show their category's name.
        var categories = categoryIds.Count == 0
            ? []
            : await db.Categories
                .Find(Builders<Category>.Filter.In(c => c.Id, categoryIds))
                .Project(c => new { c.Id, c.Name })
                .ToListAsync(cancellationToken);

        return new NameLookup(
            users.ToDictionary(u => u.Id, u => new NameLookup.UserName(u.Name, u.Role)),
            categories.ToDictionary(c => c.Id, c => c.Name));
    }

    // Which scopes each role may use (contracts/rest-api.md); any other combination is 403.
    // Each scope only narrows the visibility filter, never widens it.
    private static FilterDefinition<Ticket> ScopeFilter(CurrentUserInfo user, TicketListQuery query)
    {
        var f = Builders<Ticket>.Filter;
        var scope = query.Scope ?? DefaultScope(user.Role);

        return (scope, user.Role) switch
        {
            // VisibilityFilter already limits a customer to their own tickets; categoryId (optional)
            // narrows them to one category, so it can never show someone else's ticket.
            ("mine", UserRole.Customer) => string.IsNullOrEmpty(query.CategoryId)
                ? f.Empty
                : f.Eq(t => t.CategoryId, query.CategoryId),

            // The agent's queue: only tickets assigned to them (from any category).
            ("assigned", UserRole.Agent) => f.Eq(t => t.AssignedAgentId, user.UserId),

            // Tickets in the agent's categories, whoever they are assigned to (read-only unless
            // assigned to this agent).
            ("category", UserRole.Agent) => AgentCategoryFilter(user, query.CategoryId),

            // Admins see every ticket; categoryId (optional) narrows to one category, deleted ones included.
            ("all", UserRole.Admin) => string.IsNullOrEmpty(query.CategoryId)
                ? f.Empty
                : f.Eq(t => t.CategoryId, query.CategoryId),

            _ => throw AppException.Forbidden(),
        };
    }

    // The agent's own category. Asking for another category is 403; an agent with no category
    // (theirs was deleted) gets an empty list rather than an error.
    private static FilterDefinition<Ticket> AgentCategoryFilter(CurrentUserInfo user, string? categoryId)
    {
        var f = Builders<Ticket>.Filter;

        if (!string.IsNullOrEmpty(categoryId) && categoryId != user.CategoryId)
        {
            throw AppException.Forbidden();
        }

        return user.CategoryId is null
            ? f.Where(_ => false)
            : f.Eq(t => t.CategoryId, user.CategoryId);
    }

    private static string DefaultScope(UserRole role) => role switch
    {
        UserRole.Customer => "mine",
        UserRole.Agent => "assigned",
        _ => "all",
    };

    // Query-string dates arrive without a time zone; treat them as UTC like everything stored.
    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
