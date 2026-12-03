using System.Text.RegularExpressions;
using API.DTOs.Common;
using API.DTOs.Users;
using API.Helpers.Auth;
using API.Infrastructure.Data;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;
using API.Services.Email;
using Hangfire;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Services.Users;

// User reads for pickers, and admin user management: list, get, invite, edit. Users are never
// deleted or deactivated (FR-025). The rules that keep "every category has a default agent who
// belongs to it" true are checked here.
public class UserService(
    MongoDbContext db,
    EmailService emailService,
    TimeProvider time,
    IBackgroundJobClient backgroundJobs,
    ILogger<UserService> logger)
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromHours(72);

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    // All agents sorted by name, each with their category's name and whether they are its default
    // agent. With categoryId, only that category's agents. Used by the reassign dialog and the
    // category default-agent picker.
    public async Task<IReadOnlyList<AgentDto>> ListAgentsAsync(string? categoryId = null,
        CancellationToken cancellationToken = default)
    {
        var filter = Builders<User>.Filter.Eq(u => u.Role, UserRole.Agent);
        if (!string.IsNullOrEmpty(categoryId))
        {
            filter &= Builders<User>.Filter.Eq(u => u.CategoryId, categoryId);
        }

        var agents = await db.Users
            .Find(filter)
            .SortBy(u => u.Name)
            .Project(u => new { u.Id, u.Name, u.CategoryId })
            .ToListAsync(cancellationToken);

        // One query for every category in the list; a deleted one counts as no category.
        var categoryIds = agents.Where(a => a.CategoryId != null).Select(a => a.CategoryId!).Distinct().ToList();
        var categories = await db.Categories
            .Find(c => categoryIds.Contains(c.Id) && !c.IsDeleted)
            .Project(c => new { c.Id, c.Name, c.DefaultAgentId })
            .ToListAsync(cancellationToken);
        var byId = categories.ToDictionary(c => c.Id);

        return agents
            .Select(a =>
            {
                var category = a.CategoryId is not null ? byId.GetValueOrDefault(a.CategoryId) : null;
                return new AgentDto(a.Id, a.Name, category?.Id, category?.Name, category?.DefaultAgentId == a.Id);
            })
            .ToList();
    }

    // A page of users, sorted by name. Role filter (the admin page's Customers / Agents tabs) and a
    // search on name or email.
    public async Task<PagedResult<UserDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken = default)
    {
        var f = Builders<User>.Filter;
        var filter = f.Empty;

        if (query.Role is { } role)
        {
            filter &= f.Eq(u => u.Role, role);
        }

        var q = query.Q?.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            // Case-insensitive "contains"; Regex.Escape so characters like "+" or "." are matched literally.
            var pattern = new BsonRegularExpression(Regex.Escape(q), "i");
            filter &= f.Or(f.Regex(u => u.Name, pattern), f.Regex(u => u.Email, pattern));
        }

        var totalCount = await db.Users.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var users = await db.Users
            .Find(filter)
            .SortBy(u => u.Name)
            .ThenBy(u => u.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Limit(query.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<UserDto>(users.Select(UserDto.From).ToList(), query.Page, query.PageSize, totalCount);
    }

    public async Task<UserDto> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        return UserDto.From(await FindAsync(id, cancellationToken));
    }

    // Invites a user: no password yet, an emailed link (valid 72 h) lets them choose one. If the
    // email never arrives, they can use "Forgot password" to get a new link.
    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var role = request.Role!.Value;
        var categoryId = await CheckCategoryAsync(role, request.CategoryId, cancellationToken);
        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.Find(u => u.Email == email).AnyAsync(cancellationToken))
        {
            throw AppException.EmailTaken();
        }

        // No link (token) yet: the background job creates it when it sends the invitation.
        var now = UtcNow;
        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Role = role,
            CategoryId = categoryId,
            PasswordHash = null,
            // Setting the password through the link proves the inbox, which also verifies the email.
            EmailVerified = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await db.Users.InsertOneAsync(user, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw AppException.EmailTaken();
        }

        logger.LogInformation("User {UserId} invited as {Role}", user.Id, role);
        // Queue the invitation email as a Hangfire job, so the admin's request doesn't wait for SMTP.
        backgroundJobs.Enqueue<UserService>(service => service.SendInvitationEmailAsync(user.Id, CancellationToken.None));
        return UserDto.From(user);
    }

    // The Hangfire job: makes the invitation link (valid 72 h), stores its hash, and sends the email.
    // Skips users who already chose a password. Throws if sending fails, so Hangfire retries (up to 3
    // times); each retry makes a new link. Public because Hangfire calls it.
    [AutomaticRetry(Attempts = 3)]
    public async Task SendInvitationEmailAsync(string userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.Find(u => u.Id == userId).FirstOrDefaultAsync(cancellationToken);
        if (user is null || user.PasswordHash is not null)
        {
            return;
        }

        var token = TokenHelper.GenerateToken();
        var now = UtcNow;

        await db.Users.UpdateOneAsync(
            u => u.Id == user.Id,
            Builders<User>.Update
                .Set(u => u.PasswordResetTokenHash, TokenHelper.Hash(token))
                .Set(u => u.PasswordResetExpiresAt, now + InvitationLifetime)
                .Set(u => u.UpdatedAt, now),
            cancellationToken: cancellationToken);

        await emailService.SendInvitationAsync(user, token, throwOnFailure: true);
        logger.LogInformation("Invitation email sent to user {UserId}", user.Id);
    }

    // Edits name, role, and category. Guards: an admin can't remove their own Admin role (so there
    // is always someone who can manage users), and a category's default agent can't stop being an
    // agent or move to another category (choose another default agent for the category first).
    public async Task<UserDto> UpdateAsync(CurrentUserInfo admin, string id, UpdateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await FindAsync(id, cancellationToken);
        var role = request.Role!.Value;
        var categoryId = await CheckCategoryAsync(role, request.CategoryId, cancellationToken);

        if (user.Id == admin.UserId && role != UserRole.Admin)
        {
            throw AppException.Validation("role", "You can't remove your own Admin role.");
        }

        var defaultFor = await db.Categories
            .Find(c => c.DefaultAgentId == user.Id && !c.IsDeleted)
            .Project(c => c.Id)
            .ToListAsync(cancellationToken);
        if (defaultFor.Any(id => role != UserRole.Agent || categoryId != id))
        {
            throw AppException.AgentIsDefault();
        }

        var updated = await db.Users.FindOneAndUpdateAsync(
            u => u.Id == user.Id,
            Builders<User>.Update
                .Set(u => u.Name, request.Name.Trim())
                .Set(u => u.Role, role)
                .Set(u => u.CategoryId, categoryId)
                .Set(u => u.UpdatedAt, UtcNow),
            new FindOneAndUpdateOptions<User> { ReturnDocument = ReturnDocument.After },
            cancellationToken);

        logger.LogInformation("User {UserId} updated by {AdminId}: role {Role}", user.Id, admin.UserId, role);
        return UserDto.From(updated);
    }

    private async Task<User> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw AppException.NotFound();
        }

        return await db.Users.Find(u => u.Id == id).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound();
    }

    // FR-146: an agent belongs to exactly one existing, non-deleted category; other roles to none
    // (whatever was sent is ignored). Returns the id to store.
    // One exception keeps a new system usable: while no category exists yet, an agent may be saved
    // without one, because a category needs an agent as its default agent. Creating that category
    // with them as default agent then moves them into it.
    private async Task<string?> CheckCategoryAsync(UserRole role, string? requested, CancellationToken cancellationToken)
    {
        if (role != UserRole.Agent)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(requested))
        {
            var anyCategory = await db.Categories.Find(c => !c.IsDeleted).AnyAsync(cancellationToken);
            return anyCategory
                ? throw AppException.Validation("categoryId", "Choose a category for this agent.")
                : null;
        }

        var exists = ObjectId.TryParse(requested, out _)
            && await db.Categories.Find(c => c.Id == requested && !c.IsDeleted).AnyAsync(cancellationToken);
        return exists
            ? requested
            : throw AppException.Validation("categoryId", "This category no longer exists. Choose another one.");
    }
}
