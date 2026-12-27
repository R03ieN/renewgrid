using Microsoft.AspNetCore.Http.HttpResults;
using Renewgrid.Api.Contracts;
using Renewgrid.Api.Services;

namespace Renewgrid.Api.Endpoints;

public static class ReportEndpoints
{
    // Registers reporting endpoints under /api/v1/reports.
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/reports")
            .WithTags("Reports");

        group.MapGet("/summary", GetSummary);

        return app;
    }

    // Returns normalized monthly/yearly burn totals and category breakdown.
    private static async Task<Ok<BurnSummaryResponse>> GetSummary(
        SubscriptionService subscriptionService,
        CancellationToken ct)
    {
        var summary = await subscriptionService.GetBurnSummaryAsync(ct);
        return TypedResults.Ok(summary);
    }
}