using API.Models.Entities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace API.Infrastructure.Data;

// Creates every index from data-model.md when the app starts. CreateMany is idempotent: an index
// that already exists with the same definition is left alone, so running this on every start is
// safe and keeps every environment (your Atlas cluster, production) identical.
// cancellationToken is passed to allow graceful shutdown if the app is stopped (ctrl+C) while creating indexes.
public class DatabaseInitializer(MongoDbContext db, ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        // Agents used to have a list of categories; now they have one (US6). Convert old documents
        // and drop the old index before the new one is created.
        await ConvertAgentCategoriesAsync(cancellationToken);
        await DropIndexIfExistsAsync(db.Users, "categoryIds_1", cancellationToken);

        // Notifications from before US8 were already emailed the old way; never email them again.
        await MarkOldNotificationsEmailedAsync(cancellationToken);

        // users: sign-in looks up by email (unique), admin lists filter by role, pickers by category.
        var userKeys = Builders<User>.IndexKeys;
        await db.Users.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<User>(userKeys.Ascending(u => u.Email), new CreateIndexOptions { Unique = true }),
            new CreateIndexModel<User>(userKeys.Ascending(u => u.Role)),
            new CreateIndexModel<User>(userKeys.Ascending(u => u.CategoryId)),
        ], cancellationToken);

        // categories: names are unique ignoring case and spaces (deleted ones keep their name).
        await db.Categories.Indexes.CreateOneAsync(
            new CreateIndexModel<Category>(
                Builders<Category>.IndexKeys.Ascending(c => c.NameNormalized),
                new CreateIndexOptions { Unique = true }),
            cancellationToken: cancellationToken);

        // tickets: one index per list screen, matching its filter and sort order.
        var ticketKeys = Builders<Ticket>.IndexKeys;
        await db.Tickets.Indexes.CreateManyAsync(
        [
            // Customer "My tickets", newest activity first. (customerId + updatedAt)
            new CreateIndexModel<Ticket>(ticketKeys.Ascending(t => t.CustomerId).Descending(t => t.UpdatedAt)),
            // Agent queue: filter by agent and status, sort by priority then date.
            new CreateIndexModel<Ticket>(ticketKeys
                .Ascending(t => t.AssignedAgentId)
                .Ascending(t => t.Status)
                .Descending(t => t.PriorityRank)
                .Descending(t => t.CreatedAt)),
            // Agent category view.
            new CreateIndexModel<Ticket>(ticketKeys
                .Ascending(t => t.CategoryId)
                .Ascending(t => t.Status)
                .Descending(t => t.CreatedAt)),
            // Dashboard date range.
            new CreateIndexModel<Ticket>(ticketKeys.Ascending(t => t.CreatedAt)),
            // Keyword search; a match in the title counts three times as much as in the description.
            // Weights purpose:
            // If searches "payment" and title contains "payment" and description contains "payment"
            // Title gets 3 points, description gets 1 point, so title is more relevant
            new CreateIndexModel<Ticket>(
                ticketKeys.Text(t => t.Title).Text(t => t.Description),
                new CreateIndexOptions { Weights = new BsonDocument { { "title", 3 }, { "description", 1 } } }),
        ], cancellationToken);

        // ticketComments: load one ticket's conversation in order.
        await db.Comments.Indexes.CreateOneAsync(
            new CreateIndexModel<Comment>(
                Builders<Comment>.IndexKeys.Ascending(c => c.TicketId).Ascending(c => c.CreatedAt)),
            cancellationToken: cancellationToken);

        // notifications: every query is "this user's notifications", so recipientId comes first.
        var notificationKeys = Builders<Notification>.IndexKeys;
        await db.Notifications.Indexes.CreateManyAsync(
        [
            // Bell list and notifications page, newest first.
            new CreateIndexModel<Notification>(notificationKeys
                .Ascending(n => n.RecipientId)
                .Descending(n => n.CreatedAt)),
            // Unread count and "mark all as read".
            new CreateIndexModel<Notification>(notificationKeys
                .Ascending(n => n.RecipientId)
                .Ascending(n => n.IsRead)),
            // US8: the background check's "unread, not emailed, older than the delay" search.
            new CreateIndexModel<Notification>(notificationKeys
                .Ascending(n => n.IsRead)
                .Ascending(n => n.EmailedAt)
                .Ascending(n => n.CreatedAt)),
        ], cancellationToken);
    }

    // FR-158: notifications saved before US8 have no "emailedAt" field at all. New ones always store it
    // (as null until emailed), so "field missing" means "old". Runs on every start; after the first
    // run it finds nothing.
    private async Task MarkOldNotificationsEmailedAsync(CancellationToken cancellationToken)
    {
        var result = await db.Notifications.UpdateManyAsync(
            Builders<Notification>.Filter.Exists(n => n.EmailedAt, false),
            Builders<Notification>.Update.Set(n => n.EmailedAt, DateTime.UtcNow),
            cancellationToken: cancellationToken);

        if (result.ModifiedCount > 0)
        {
            logger.LogInformation("Marked {Count} older notifications as already emailed", result.ModifiedCount);
        }
    }

    // FR-151: users stored before US6 have a "categoryIds" array. Each keeps one category: the one they
    // are the (not deleted) default agent of, otherwise the first in the list. Runs on every start but
    // only finds documents that still have the old field, so after the first run it does nothing.
    // The User class no longer has that field, so the documents are read raw, as BsonDocuments
    // (like reading plain objects with the MongoDB Node driver instead of a Mongoose model).
    private const string OldCategoryField = "categoryIds";

    private async Task ConvertAgentCategoriesAsync(CancellationToken cancellationToken)
    {
        var rawUsers = db.Users.Database.GetCollection<BsonDocument>(db.Users.CollectionNamespace.CollectionName);
        var oldField = Builders<BsonDocument>.Filter.Exists(OldCategoryField);

        var oldUsers = await rawUsers.Find(oldField)
            .Project(Builders<BsonDocument>.Projection.Include("_id").Include(OldCategoryField))
            .ToListAsync(cancellationToken);

        foreach (var doc in oldUsers)
        {
            var userId = doc["_id"].AsObjectId.ToString();
            var categoryIds = doc[OldCategoryField].IsBsonArray
                ? doc[OldCategoryField].AsBsonArray.Select(v => v.ToString()!).ToList()
                : [];

            // The category this user is default agent of wins; deleted ones don't count.
            var defaultOf = categoryIds.Count == 0
                ? null
                : await db.Categories
                    .Find(c => c.DefaultAgentId == userId && !c.IsDeleted && categoryIds.Contains(c.Id))
                    .Project(c => c.Id)
                    .FirstOrDefaultAsync(cancellationToken);
            var kept = defaultOf ?? categoryIds.FirstOrDefault();

            var update = Builders<BsonDocument>.Update.Unset(OldCategoryField);
            update = kept is null
                ? update.Set("categoryId", BsonNull.Value)
                : update.Set("categoryId", ObjectId.Parse(kept));
            await rawUsers.UpdateOneAsync(Builders<BsonDocument>.Filter.Eq("_id", doc["_id"]), update,
                cancellationToken: cancellationToken);

            logger.LogInformation("Converted user {UserId}: {Count} categories → kept {CategoryId}",
                userId, categoryIds.Count, kept ?? "none");
        }
    }

    // MongoDB throws when dropping an index that isn't there; on a fresh database that is normal.
    private static async Task DropIndexIfExistsAsync<T>(IMongoCollection<T> collection, string name,
        CancellationToken cancellationToken)
    {
        try
        {
            await collection.Indexes.DropOneAsync(name, cancellationToken);
        }
        catch (MongoCommandException ex) when (ex.CodeName == "IndexNotFound")
        {
            // Already gone.
        }
    }
}
