using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Renewgrid.Api.Contracts;
using Renewgrid.Api.Data;
using Renewgrid.Api.Models;

namespace Renewgrid.Api.Endpoints;

public static class SubscriptionEndpoints
{
    // Registers all v1 subscription CRUD and price-history routes under /api/v1/subscriptions.
    public static IEndpointRouteBuilder MapSubscriptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/subscriptions")
            .WithTags("Subscriptions");

        group.MapGet("/", GetAll);
        group.MapGet("/{id:int}", GetById).WithName("GetSubscriptionById");
        group.MapPost("/", Create);
        group.MapPut("/{id:int}", Update);
        group.MapDelete("/{id:int}", Delete);
        group.MapGet("/{id:int}/price-history", GetPriceHistory);

        return app;
    }

    // Lists all subscriptions using a read-only projection (AsNoTracking skips change-tracker overhead).
    private static async Task<Ok<List<SubscriptionResponse>>> GetAll(
        AppDbContext db,
        CancellationToken ct)
    {
        var items = await db.Subscriptions
            .AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => new SubscriptionResponse(
                s.Id, s.Name, s.Category, s.Amount, s.BillingCycle, s.NextRenewalDate, s.IsActive))
            .ToListAsync(ct);

        return TypedResults.Ok(items);
    }

    // Fetches a single subscription by ID, returning 404 if it does not exist.
    private static async Task<Results<Ok<SubscriptionResponse>, NotFound>> GetById(
        int id,
        AppDbContext db,
        CancellationToken ct)
    {
        var item = await db.Subscriptions
            .AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SubscriptionResponse(
                s.Id, s.Name, s.Category, s.Amount, s.BillingCycle, s.NextRenewalDate, s.IsActive))
            .FirstOrDefaultAsync(ct);

        return item is null ? TypedResults.NotFound() : TypedResults.Ok(item);
    }

    // Creates a new subscription and returns 201 Created with a Location header pointing to GetById.
    private static async Task<CreatedAtRoute<SubscriptionResponse>> Create(
        CreateSubscriptionRequest request,
        AppDbContext db,
        CancellationToken ct)
    {
        var subscription = new Subscription
        {
            Name = request.Name.Trim(),
            Category = request.Category.Trim(),
            Amount = request.Amount,
            BillingCycle = request.BillingCycle,
            NextRenewalDate = request.NextRenewalDate,
            IsActive = true
        };

        db.Subscriptions.Add(subscription);
        await db.SaveChangesAsync(ct);

        var response = new SubscriptionResponse(
            subscription.Id,
            subscription.Name,
            subscription.Category,
            subscription.Amount,
            subscription.BillingCycle,
            subscription.NextRenewalDate,
            subscription.IsActive);

        return TypedResults.CreatedAtRoute(response, "GetSubscriptionById", new { id = subscription.Id });
    }

    // Updates a subscription and logs a PriceChange in the same transaction whenever the amount changes.
    private static async Task<Results<Ok<SubscriptionResponse>, NotFound>> Update(
        int id,
        UpdateSubscriptionRequest request,
        AppDbContext db,
        CancellationToken ct)
    {
        var subscription = await db.Subscriptions.FindAsync([id], ct);
        if (subscription is null)
        {
            return TypedResults.NotFound();
        }

        // Record the price change before overwriting subscription.Amount so OldAmount is preserved.
        if (subscription.Amount != request.Amount)
        {
            db.PriceChanges.Add(new PriceChange
            {
                SubscriptionId = subscription.Id,
                OldAmount = subscription.Amount,
                NewAmount = request.Amount,
                EffectiveDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        }

        subscription.Name = request.Name.Trim();
        subscription.Category = request.Category.Trim();
        subscription.Amount = request.Amount;
        subscription.BillingCycle = request.BillingCycle;
        subscription.NextRenewalDate = request.NextRenewalDate;
        subscription.IsActive = request.IsActive;

        await db.SaveChangesAsync(ct);

        var response = new SubscriptionResponse(
            subscription.Id,
            subscription.Name,
            subscription.Category,
            subscription.Amount,
            subscription.BillingCycle,
            subscription.NextRenewalDate,
            subscription.IsActive);

        return TypedResults.Ok(response);
    }

    // Deletes a subscription in a single SQL statement; SQLite cascades child price changes and reminder logs.
    private static async Task<Results<NoContent, NotFound>> Delete(
        int id,
        AppDbContext db,
        CancellationToken ct)
    {
        var deleted = await db.Subscriptions
            .Where(s => s.Id == id)
            .ExecuteDeleteAsync(ct);

        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    // Returns price-change history for a subscription (newest first), or 404 if the subscription doesn't exist.
    private static async Task<Results<Ok<List<PriceChangeResponse>>, NotFound>> GetPriceHistory(
        int id,
        AppDbContext db,
        CancellationToken ct)
    {
        var exists = await db.Subscriptions
            .AsNoTracking()
            .AnyAsync(s => s.Id == id, ct);

        if (!exists)
        {
            return TypedResults.NotFound();
        }

        var history = await db.PriceChanges
            .AsNoTracking()
            .Where(p => p.SubscriptionId == id)
            .OrderByDescending(p => p.EffectiveDate)
            .ThenByDescending(p => p.Id)
            .Select(p => new PriceChangeResponse(p.Id, p.OldAmount, p.NewAmount, p.EffectiveDate))
            .ToListAsync(ct);

        return TypedResults.Ok(history);
    }
}