using API.DTOs.Categories;
using API.Infrastructure.Data;
using API.Models.Entities;
using API.Models.Enums;
using API.Services.Common;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Services.Categories;

// Category reads and admin create/edit/delete/restore. Each agent belongs
// to exactly one (User.CategoryId), so agent names and counts are looked up from users, not stored
// on categories. Rule kept here: every category has a default agent who is an Agent in that category.
public class CategoryService(
    MongoDbContext db,
    TimeProvider time,
    ILogger<CategoryService> logger)
{
    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    // Non-deleted categories, sorted by name. Customers only need id and name to pick a category for
    // a new ticket, so the agent fields are left null for them.
    // includeDeleted (admins only, FR-155) adds deleted categories, so the admin's ticket filter can
    // find tickets still sitting in one.
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(CurrentUserInfo user, bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        if (includeDeleted && user.Role != UserRole.Admin)
        {
            throw AppException.Forbidden();
        }

        var filter = includeDeleted
            ? Builders<Category>.Filter.Empty
            : Builders<Category>.Filter.Eq(c => c.IsDeleted, false);
        var categories = await db.Categories
            .Find(filter)
            .SortBy(c => c.NameNormalized)
            .ToListAsync(cancellationToken);

        if (user.Role == UserRole.Customer)
        {
            return categories.Select(c => new CategoryDto(c.Id, c.Name, null, null, null, c.IsDeleted)).ToList();
        }

        return await ToDtosAsync(categories, cancellationToken);
    }

    // One category (admin edit dialog). Deleted categories are treated as missing.
    public async Task<CategoryDto> GetAsync(string id, CancellationToken cancellationToken = default)
    {
        var category = await FindAsync(id, cancellationToken);
        return (await ToDtosAsync([category], cancellationToken))[0];
    }

    public async Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        var normalized = Normalize(name);
        await EnsureCanLeadNewCategoryAsync(request.DefaultAgentId, cancellationToken);

        // FR-152/FR-154: an active category with this name → name_taken; a deleted one → ask the admin
        // whether to restore it instead (nothing is saved here).
        var sameName = await db.Categories
            .Find(c => c.NameNormalized == normalized)
            .Project(c => new { c.Id, c.IsDeleted })
            .FirstOrDefaultAsync(cancellationToken);
        if (sameName is not null)
        {
            throw sameName.IsDeleted ? AppException.CategoryDeletedExists(sameName.Id) : AppException.NameTaken();
        }

        var now = UtcNow;
        var category = new Category
        {
            Name = name,
            NameNormalized = normalized,
            DefaultAgentId = request.DefaultAgentId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        try
        {
            await db.Categories.InsertOneAsync(category, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            // Two admins saved the same name at the same moment; the unique index caught it.
            throw AppException.NameTaken();
        }

        // The default agent moves into the new category (their category changes).
        await MoveAgentToCategoryAsync(category.DefaultAgentId, category.Id, cancellationToken);
        logger.LogInformation("Category {CategoryId} created", category.Id);
        return await GetAsync(category.Id, cancellationToken);
    }

    // FR-153: brings a deleted category back — same id and name, so its old tickets are under it again.
    // Restoring only sets IsDeleted back to false; nothing new is created. The default agent is the one
    // the admin chose in the create form; they must meet the same rule as for a new category and move
    // into it, so the restored category always has a valid default agent.
    public async Task<CategoryDto> RestoreAsync(string id, RestoreCategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = ObjectId.TryParse(id, out _)
            ? await db.Categories.Find(c => c.Id == id && c.IsDeleted).FirstOrDefaultAsync(cancellationToken)
            : null;
        if (category is null)
        {
            throw AppException.NotFound();
        }

        await EnsureCanLeadNewCategoryAsync(request.DefaultAgentId, cancellationToken);

        await db.Categories.UpdateOneAsync(
            c => c.Id == category.Id,
            Builders<Category>.Update
                .Set(c => c.IsDeleted, false)
                .Set(c => c.DefaultAgentId, request.DefaultAgentId)
                .Set(c => c.UpdatedAt, UtcNow),
            cancellationToken: cancellationToken);

        await MoveAgentToCategoryAsync(request.DefaultAgentId, category.Id, cancellationToken);
        logger.LogInformation("Category {CategoryId} restored with default agent {AgentId}",
            category.Id, request.DefaultAgentId);
        return await GetAsync(category.Id, cancellationToken);
    }

    // Rename and/or change the default agent. The new default agent must already work in this category
    // (FR-149), so nobody moves here; the old default agent simply stays in it.
    public async Task<CategoryDto> UpdateAsync(string id, CategoryRequest request,
        CancellationToken cancellationToken = default)
    {
        var category = await FindAsync(id, cancellationToken);
        var name = request.Name.Trim();
        var normalized = Normalize(name);
        await EnsureAgentInCategoryAsync(request.DefaultAgentId, category.Id, cancellationToken);
        await EnsureNameFreeAsync(normalized, category.Id, cancellationToken);

        try
        {
            await db.Categories.UpdateOneAsync(
                c => c.Id == category.Id,
                Builders<Category>.Update
                    .Set(c => c.Name, name)
                    .Set(c => c.NameNormalized, normalized)
                    .Set(c => c.DefaultAgentId, request.DefaultAgentId)
                    .Set(c => c.UpdatedAt, UtcNow),
                cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw AppException.NameTaken();
        }

        logger.LogInformation("Category {CategoryId} updated", category.Id);
        return await GetAsync(category.Id, cancellationToken);
    }

    // Soft delete: the document stays (tickets look its name up by id), but it is hidden everywhere.
    // Refused while agents other than the default agent still work in it (FR-148): the admin moves
    // them first. The default agent is then left with no category until an admin gives them one;
    // they keep the tickets assigned to them.
    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var category = await FindAsync(id, cancellationToken);

        var hasOtherAgents = await db.Users
            .Find(u => u.CategoryId == category.Id && u.Id != category.DefaultAgentId)
            .AnyAsync(cancellationToken);
        if (hasOtherAgents)
        {
            throw AppException.CategoryHasAgents();
        }

        await db.Categories.UpdateOneAsync(
            c => c.Id == category.Id,
            Builders<Category>.Update
                .Set(c => c.IsDeleted, true)
                .Set(c => c.UpdatedAt, UtcNow),
            cancellationToken: cancellationToken);

        await db.Users.UpdateOneAsync(
            u => u.Id == category.DefaultAgentId && u.CategoryId == category.Id,
            Builders<User>.Update
                .Set(u => u.CategoryId, null)
                .Set(u => u.UpdatedAt, UtcNow),
            cancellationToken: cancellationToken);

        logger.LogInformation("Category {CategoryId} deleted; default agent {AgentId} has no category now",
            category.Id, category.DefaultAgentId);
    }

    private async Task<Category> FindAsync(string id, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            throw AppException.NotFound();
        }

        return await db.Categories.Find(c => c.Id == id && !c.IsDeleted).FirstOrDefaultAsync(cancellationToken)
            ?? throw AppException.NotFound();
    }

    private static string Normalize(string name) => name.Trim().ToLowerInvariant();

    // For renames (FR-154). Deleted categories count too: they keep their name, and restoring is only
    // offered when creating, so a rename can't take a deleted category's name.
    private async Task EnsureNameFreeAsync(string normalized, string? exceptId, CancellationToken cancellationToken)
    {
        var taken = await db.Categories
            .Find(c => c.NameNormalized == normalized && c.Id != exceptId)
            .AnyAsync(cancellationToken);
        if (taken)
        {
            throw AppException.NameTaken();
        }
    }

    // FR-149, for a new (or restored) category: the default agent must be an Agent who has no
    // category, or whose category is deleted, or who is not the default agent of their current
    // one — because a category can't be left without its default agent.
    private async Task EnsureCanLeadNewCategoryAsync(string agentId, CancellationToken cancellationToken)
    {
        var agent = ObjectId.TryParse(agentId, out _)
            ? await db.Users.Find(u => u.Id == agentId && u.Role == UserRole.Agent)
                .Project(u => new { u.Id, u.CategoryId })
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (agent is null)
        {
            throw AppException.AgentNotEligible();
        }

        var leadsCurrentCategory = agent.CategoryId is not null
            && await db.Categories
                .Find(c => c.Id == agent.CategoryId && c.DefaultAgentId == agent.Id && !c.IsDeleted)
                .AnyAsync(cancellationToken);
        if (leadsCurrentCategory)
        {
            throw AppException.AgentIsDefault();
        }
    }

    // FR-149, for an existing category: the default agent must already be an Agent in it.
    private async Task EnsureAgentInCategoryAsync(string agentId, string categoryId, CancellationToken cancellationToken)
    {
        var inCategory = ObjectId.TryParse(agentId, out _)
            && await db.Users
                .Find(u => u.Id == agentId && u.Role == UserRole.Agent && u.CategoryId == categoryId)
                .AnyAsync(cancellationToken);
        if (!inCategory)
        {
            throw AppException.AgentNotEligible();
        }
    }

    // Puts the agent in this category, replacing their previous one (an agent has exactly one).
    private async Task MoveAgentToCategoryAsync(string agentId, string categoryId, CancellationToken cancellationToken)
    {
        await db.Users.UpdateOneAsync(
            u => u.Id == agentId,
            Builders<User>.Update
                .Set(u => u.CategoryId, categoryId)
                .Set(u => u.UpdatedAt, UtcNow),
            cancellationToken: cancellationToken);
    }

    // Adds the default agent's name and the number of agents. One query loads every agent in any of
    // the categories; a default agent always belongs to their category, so their name is in that list.
    private async Task<IReadOnlyList<CategoryDto>> ToDtosAsync(IReadOnlyList<Category> categories,
        CancellationToken cancellationToken)
    {
        var categoryIds = categories.Select(c => c.Id).ToList();
        var agents = await db.Users
            .Find(Builders<User>.Filter.And(
                Builders<User>.Filter.Eq(u => u.Role, UserRole.Agent),
                Builders<User>.Filter.In(u => u.CategoryId, categoryIds)))
            .Project(u => new { u.Id, u.Name, u.CategoryId })
            .ToListAsync(cancellationToken);

        var agentNames = agents.ToDictionary(a => a.Id, a => a.Name);

        return categories
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.DefaultAgentId,
                agentNames.GetValueOrDefault(c.DefaultAgentId),
                agents.Count(a => a.CategoryId == c.Id),
                c.IsDeleted))
            .ToList();
    }
}
