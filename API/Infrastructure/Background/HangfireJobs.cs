using API.Infrastructure.Settings;
using API.Services.Notifications;
using API.Services.Tickets;
using Hangfire;
using Hangfire.Mongo;
using Hangfire.Mongo.Migration.Strategies;
using Hangfire.Mongo.Migration.Strategies.Backup;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace API.Infrastructure.Background;

// Work that runs on a schedule, with no user request (FR-159, FR-162), done by Hangfire. Hangfire is
// like node-cron plus a job queue: we tell it "run this method on this schedule", it stores the
// schedule and each run in MongoDB, runs the method in its own scope (fresh scoped services, like a
// request), retries a failed run, and shows everything on a dashboard (/hangfire, development only).
//
//   - Close Resolved tickets whose 7 days have passed: daily (00:00 UTC).
//   - Email notifications left unread for an hour: hourly (on the hour).
//
// Both also run once at every start-up (ScheduleRecurringJobs), so nothing waits for the first
// scheduled time.
public static class HangfireJobs
{
    public const string CloseExpiredTickets = "close-expired-tickets";
    public const string EmailUnreadUpdates = "email-unread-updates";

    // Program.cs, with the other services: Hangfire's storage (our MongoDB database, its collections
    // prefixed "hangfire.") and the Hangfire server that runs the jobs inside the API.
    public static IServiceCollection AddHangfireJobs(this IServiceCollection services)
    {
        services.AddHangfire((serviceProvider, config) => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            //How the job's class name is saved -> A short form like "API.Services.Tickets.TicketService, API",
            //without version numbers, so a rebuilt app can still read jobs saved earlier.
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseMongoStorage(
                serviceProvider.GetRequiredService<IMongoClient>(),
                serviceProvider.GetRequiredService<IOptions<MongoOptions>>().Value.Database,
                new MongoStorageOptions
                {
                    Prefix = "hangfire",
                    // Creates or upgrades Hangfire's own collections on start-up, keeping a backup.
                    MigrationOptions = new MongoMigrationOptions
                    {
                        MigrationStrategy = new MigrateMongoMigrationStrategy(),
                        BackupStrategy = new CollectionMongoBackupStrategy(),
                    },
                    // Poll for queued jobs: works on any MongoDB (no replica set or capped collections needed).
                    CheckQueuedJobsStrategy = CheckQueuedJobsStrategy.Poll,
                    // Check the queue every 5 s (default 15 s), so a queued sign-up email goes out quickly.
                    QueuePollInterval = TimeSpan.FromSeconds(5),
                    // How often the clean-up looks for expired runs and deletes them.
                    JobExpirationCheckInterval = TimeSpan.FromHours(1),
                })
            .WithJobExpirationTimeout(TimeSpan.FromDays(1)));

        services.AddHangfireServer();
        return services;
    }

    // Program.cs, after the app is built: (re)register the two schedules. AddOrUpdate with a fixed id
    // means restarting the API updates the schedule instead of adding a second copy.
    // Hangfire creates TicketService / NotificationService from DI for each run and passes its own
    // cancellation token in place of CancellationToken.None.
    public static void ScheduleRecurringJobs(this WebApplication app)
    {
        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();

        jobs.AddOrUpdate<TicketService>(
            CloseExpiredTickets,
            service => service.AutoCloseExpiredAsync(CancellationToken.None),
            Cron.Daily());

        jobs.AddOrUpdate<NotificationService>(
            EmailUnreadUpdates,
            service => service.SendDueEmailsAsync(CancellationToken.None),
            Cron.Hourly());

        // Run both once now, instead of waiting for the first scheduled time (the next full hour, or
        // midnight): anything that became due while the API was off is handled at start-up. After
        // this, each keeps its own schedule.
        jobs.Trigger(CloseExpiredTickets);
        jobs.Trigger(EmailUnreadUpdates);
    }
}
