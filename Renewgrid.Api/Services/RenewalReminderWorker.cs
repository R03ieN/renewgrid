using Microsoft.EntityFrameworkCore;
using Renewgrid.Api.Data;
using Renewgrid.Api.Models;

namespace Renewgrid.Api.Services;

// Periodically checks for active subscriptions due soon and logs idempotent reminders.
public sealed class RenewalReminderWorker(
    IDbContextFactory<AppDbContext> dbFactory,
    ILogger<RenewalReminderWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
    private const int LookaheadDays = 7;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Run once on startup so reminders are evaluated immediately instead of waiting a full interval.
        await RunTickSafelyAsync(stoppingToken);

        using var timer = new PeriodicTimer(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunTickSafelyAsync(stoppingToken);
        }
    }

    // Swallows transient tick errors so a background failure never tears down the HTTP API host.
    private async Task RunTickSafelyAsync(CancellationToken ct)
    {
        try
        {
            await ProcessDueRemindersAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error while processing renewal reminders.");
        }
    }

    // Finds due active subscriptions not yet reminded for their current renewal date and records ReminderLogs.
    public async Task<int> ProcessDueRemindersAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(LookaheadDays);

        var dueSubscriptions = await db.Subscriptions
            .AsNoTracking()
            .Where(s => s.IsActive
                && s.NextRenewalDate >= today
                && s.NextRenewalDate <= cutoff
                && !db.ReminderLogs.Any(r =>
                    r.SubscriptionId == s.Id && r.BillingPeriodDate == s.NextRenewalDate))
            .OrderBy(s => s.NextRenewalDate)
            .ToListAsync(ct);

        if (dueSubscriptions.Count == 0)
        {
            return 0;
        }

        var sentAtUtc = DateTime.UtcNow;

        foreach (var sub in dueSubscriptions)
        {
            logger.LogInformation(
                "Renewal reminder: {Name} ({Amount:F2}) renews on {NextRenewalDate}",
                sub.Name, sub.Amount, sub.NextRenewalDate);

            db.ReminderLogs.Add(new ReminderLog
            {
                SubscriptionId = sub.Id,
                BillingPeriodDate = sub.NextRenewalDate,
                SentAtUtc = sentAtUtc,
                Channel = "log"
            });
        }

        await db.SaveChangesAsync(ct);
        return dueSubscriptions.Count;
    }
}