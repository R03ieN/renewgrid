using Microsoft.EntityFrameworkCore;
using Renewgrid.Api.Contracts;
using Renewgrid.Api.Data;
using Renewgrid.Api.Models;

namespace Renewgrid.Api.Services;

// Encapsulates subscription reporting and billing-cycle normalization math.
public sealed class SubscriptionService(AppDbContext db)
{
    // Calculates normalized monthly/yearly burn for active subscriptions, grouped by category.
    public async Task<BurnSummaryResponse> GetBurnSummaryAsync(CancellationToken ct)
    {
        // Project only needed columns; compute decimal sums in C# because SQLite stores decimal as TEXT.
        var active = await db.Subscriptions
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new { s.Category, s.Amount, s.BillingCycle })
            .ToListAsync(ct);

        var byCategory = active
            .GroupBy(s => s.Category, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var monthly = group.Sum(s => NormalizeToMonthly(s.Amount, s.BillingCycle));
                var yearly = group.Sum(s => NormalizeToYearly(s.Amount, s.BillingCycle));

                return new CategorySpendResponse(
                    Category: group.First().Category,
                    SubscriptionCount: group.Count(),
                    MonthlyTotal: RoundMoney(monthly),
                    YearlyTotal: RoundMoney(yearly));
            })
            .OrderByDescending(c => c.MonthlyTotal)
            .ToList();

        var totalMonthly = RoundMoney(active.Sum(s => NormalizeToMonthly(s.Amount, s.BillingCycle)));
        var totalYearly = RoundMoney(active.Sum(s => NormalizeToYearly(s.Amount, s.BillingCycle)));

        return new BurnSummaryResponse(active.Count, totalMonthly, totalYearly, byCategory);
    }

    public static decimal NormalizeToMonthly(decimal amount, BillingCycle cycle) => cycle switch
    {
        BillingCycle.Monthly => amount,
        BillingCycle.Yearly => amount / 12m,
        BillingCycle.Weekly => amount * 52m / 12m,
        BillingCycle.Custom => amount, // v1 treats custom cycles as monthly until custom intervals are added
        _ => amount
    };

    public static decimal NormalizeToYearly(decimal amount, BillingCycle cycle) => cycle switch
    {
        BillingCycle.Monthly => amount * 12m,
        BillingCycle.Yearly => amount,
        BillingCycle.Weekly => amount * 52m,
        BillingCycle.Custom => amount * 12m,
        _ => amount * 12m
    };

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}