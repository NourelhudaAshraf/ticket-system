using API.Infrastructure.Data;
using API.Models.Entities;
using API.Models.Enums;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Services.Users;

// Runs once at startup (Program.cs) to make sure the system can be used (research R17):
// 1. an Admin from configuration if none exists, so someone can sign in and manage users;
// 2. in Development only, a sample agent and five help-desk categories, so US1–US3 can be tried
//    before the admin screens (US4) exist. Emails and passwords come from user secrets, never source.
public class AdminSeeder(
    MongoDbContext db,
    PasswordHasher<User> passwordHasher,
    IConfiguration configuration,
    IHostEnvironment environment,
    TimeProvider time,
    ILogger<AdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await SeedAdminAsync(cancellationToken);

        if (environment.IsDevelopment())
        {
            await SeedDevCategoriesAsync(cancellationToken);
        }
    }

    private async Task SeedAdminAsync(CancellationToken cancellationToken)
    {
        if (await db.Users.Find(u => u.Role == UserRole.Admin).AnyAsync(cancellationToken))
        {
            return;
        }

        var email = configuration["Seed:AdminEmail"];
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No admin exists and Seed:AdminEmail / Seed:AdminPassword are not set; skipping admin seed");
            return;
        }

        // Display name is optional; "Administrator" if Seed:AdminName is not set.
        var name = configuration["Seed:AdminName"];
        if (string.IsNullOrWhiteSpace(name))
        {
            name = "Administrator";
        }

        var admin = NewUser(name.Trim(), email, UserRole.Admin, password, null);
        await db.Users.InsertOneAsync(admin, cancellationToken: cancellationToken);
        logger.LogInformation("Created the initial admin {UserId}", admin.Id);
    }

    // Sample categories for a help desk. Plain names, not secrets, so they can live in code.
    private static readonly string[] DevCategoryNames =
        ["Technical Support", "Help Desk", "Billing", "Account & Access", "Hardware & Network"];

    // Sample categories for development, each with its own agent as default agent, because an agent
    // belongs to exactly one category (FR-146). The first category gets the configured agent
    // (Seed:DevAgentName, e.g. Basma); the others get agents whose email is the same address with a
    // "+tag" (basma+billing@gmail.com), which most providers deliver to the same inbox.
    // Only runs on an empty categories collection.
    private async Task SeedDevCategoriesAsync(CancellationToken cancellationToken)
    {
        if (await db.Categories.Find(FilterDefinition<Category>.Empty).AnyAsync(cancellationToken))
        {
            return;
        }

        var name = configuration["Seed:DevAgentName"];
        var email = configuration["Seed:DevAgentEmail"];
        var password = configuration["Seed:DevAgentPassword"];
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DevAgentName / Seed:DevAgentEmail / Seed:DevAgentPassword are not set; skipping sample data");
            return;
        }

        var categories = new List<Category>();
        for (var i = 0; i < DevCategoryNames.Length; i++)
        {
            var categoryName = DevCategoryNames[i];
            var categoryId = ObjectId.GenerateNewId().ToString();
            var (agentName, agentEmail) = i == 0
                ? (name.Trim(), email)
                : ($"{name.Trim()} ({categoryName})", PlusAddress(email, categoryName));

            var agentId = await EnsureAgentAsync(agentName, agentEmail, password, categoryId, cancellationToken);
            if (agentId is null)
            {
                return;
            }

            categories.Add(NewCategory(categoryId, categoryName, agentId));
        }

        await db.Categories.InsertManyAsync(categories, cancellationToken: cancellationToken);
        logger.LogInformation("Created {CategoryCount} sample categories, each with its own sample agent",
            categories.Count);
    }

    // "basma@gmail.com" + "Account & Access" → "basma+accountaccess@gmail.com".
    private static string PlusAddress(string email, string tag)
    {
        var at = email.IndexOf('@');
        var cleanTag = new string(tag.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return at < 0 ? email : $"{email[..at]}+{cleanTag}{email[at..]}";
    }

    // Creates the agent in this category, or reuses an existing agent with that email (e.g. if the
    // categories were deleted by hand but the user was not) and moves them into it. Returns null if
    // the email belongs to a non-agent.
    private async Task<string?> EnsureAgentAsync(string name, string email, string password,
        string categoryId, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var existing = await db.Users.Find(u => u.Email == normalizedEmail).FirstOrDefaultAsync(cancellationToken);

        if (existing is null)
        {
            var agent = NewUser(name, email, UserRole.Agent, password, categoryId);
            await db.Users.InsertOneAsync(agent, cancellationToken: cancellationToken);
            return agent.Id;
        }

        if (existing.Role != UserRole.Agent)
        {
            logger.LogWarning("Sample agent email belongs to user {UserId}, who is not an agent; skipping sample data",
                existing.Id);
            return null;
        }

        await db.Users.UpdateOneAsync(
            u => u.Id == existing.Id,
            Builders<User>.Update.Set(u => u.CategoryId, categoryId),
            cancellationToken: cancellationToken);
        return existing.Id;
    }

    // Seeded users can sign in straight away: they get a password and count as verified.
    private User NewUser(string name, string email, UserRole role, string password, string? categoryId)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var user = new User
        {
            Name = name,
            Email = email.Trim().ToLowerInvariant(),
            Role = role,
            CategoryId = categoryId,
            EmailVerified = true,
            CreatedAt = now,
            UpdatedAt = now,
        };
        user.PasswordHash = passwordHasher.HashPassword(user, password);
        return user;
    }

    private Category NewCategory(string id, string name, string defaultAgentId)
    {
        var now = time.GetUtcNow().UtcDateTime;
        return new Category
        {
            Id = id,
            Name = name,
            NameNormalized = name.Trim().ToLowerInvariant(),
            DefaultAgentId = defaultAgentId,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
