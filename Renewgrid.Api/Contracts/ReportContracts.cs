namespace Renewgrid.Api.Contracts;

// Monthly and yearly spend rollup for a single subscription category.
public sealed record CategorySpendResponse(
    string Category,
    int SubscriptionCount,
    decimal MonthlyTotal,
    decimal YearlyTotal);

// Normalized active subscription burn summary across all categories.
public sealed record BurnSummaryResponse(
    int ActiveSubscriptionsCount,
    decimal MonthlyBurn,
    decimal YearlyBurn,
    IReadOnlyList<CategorySpendResponse> ByCategory);