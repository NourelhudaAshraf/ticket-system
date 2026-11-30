using API.Services.Notifications;
using API.Services.Tickets;

namespace API.Infrastructure.Background;

// Work that runs on a timer inside the API, with no user request (FR-159). Like starting a
// setInterval (or node-cron job) when an Express server boots: ASP.NET Core calls ExecuteAsync once
// at startup and stops it (through stoppingToken) when the app shuts down.
//
// Every minute it:
//   1. closes Resolved tickets whose 7 days have passed (US9), then
//   2. emails notifications that stayed unread too long (US8).
// Closing first means the "closed automatically" notification exists before the email step looks.
// Each step has its own try/catch, so a failure in one never stops the other.
//
// A BackgroundService lives for the whole app (a singleton), but the services it calls are "scoped"
// (one per request). So each run creates its own small scope, like a fake request, and asks it for
// the services; the scope is thrown away at the end of the run.
public class TicketBackgroundJob(IServiceScopeFactory scopes, ILogger<TicketBackgroundJob> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run once right away, so emails that became due while the API was stopped go out now.
        await RunOnceAsync(stoppingToken);

        // PeriodicTimer ticks every minute; WaitForNextTickAsync returns false when the app stops.
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        using var scope = scopes.CreateScope();

        await RunStepAsync("closing expired tickets", stoppingToken, () =>
            scope.ServiceProvider.GetRequiredService<TicketService>().AutoCloseExpiredAsync(stoppingToken));

        await RunStepAsync("sending unread-update emails", stoppingToken, () =>
            scope.ServiceProvider.GetRequiredService<NotificationService>().SendDueEmailsAsync(stoppingToken));
    }

    // Runs one step and turns any exception into a log entry. Func<Task<int>> is "a function returning a
    // promise of a number" — like passing `async () => count` in JS.
    private async Task RunStepAsync(string step, CancellationToken stoppingToken, Func<Task<int>> action)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down; nothing to report.
        }
        catch (Exception ex)
        {
            // Logged and swallowed: one failed run (e.g. the database is briefly unreachable) must not
            // stop the loop; the next minute tries again.
            logger.LogError(ex, "Background job: {Step} failed", step);
        }
    }
}
