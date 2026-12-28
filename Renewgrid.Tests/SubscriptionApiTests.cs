using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Renewgrid.Api.Contracts;
using Renewgrid.Api.Data;
using Renewgrid.Api.Models;
using Renewgrid.Api.Services;

namespace Renewgrid.Tests;

public sealed class SubscriptionApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task Create_WithInvalidAmount_Returns400ProblemDetails()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        var invalid = new CreateSubscriptionRequest
        {
            Name = "",
            Category = "Streaming",
            Amount = -5.00m,
            BillingCycle = BillingCycle.Monthly,
            NextRenewalDate = new DateOnly(2027, 1, 15)
        };

        var response = await client.PostAsJsonAsync("/api/v1/subscriptions", invalid, JsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task CreateAndGetById_Returns201WithLocation_AndPersists()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        var request = new CreateSubscriptionRequest
        {
            Name = "Netflix",
            Category = "Streaming",
            Amount = 15.99m,
            BillingCycle = BillingCycle.Monthly,
            NextRenewalDate = new DateOnly(2027, 1, 15)
        };

        var createResponse = await client.PostAsJsonAsync("/api/v1/subscriptions", request, JsonOptions);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        var created = await createResponse.Content.ReadFromJsonAsync<SubscriptionResponse>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal("Netflix", created.Name);

        var fetched = await client.GetFromJsonAsync<SubscriptionResponse>(
            $"/api/v1/subscriptions/{created.Id}", JsonOptions);

        Assert.Equal(created, fetched);
    }

    [Fact]
    public async Task Update_WhenAmountChanges_RecordsPriceHistory()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        var created = await CreateSubscriptionAsync(client, "Netflix", "Streaming", 15.99m, BillingCycle.Monthly, new DateOnly(2027, 1, 15));

        var update = new UpdateSubscriptionRequest
        {
            Name = "Netflix",
            Category = "Streaming",
            Amount = 17.99m,
            BillingCycle = BillingCycle.Monthly,
            NextRenewalDate = new DateOnly(2027, 1, 15),
            IsActive = true
        };

        var updateResponse = await client.PutAsJsonAsync($"/api/v1/subscriptions/{created.Id}", update, JsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var history = await client.GetFromJsonAsync<List<PriceChangeResponse>>(
            $"/api/v1/subscriptions/{created.Id}/price-history", JsonOptions);

        Assert.NotNull(history);
        var change = Assert.Single(history);
        Assert.Equal(15.99m, change.OldAmount);
        Assert.Equal(17.99m, change.NewAmount);
    }

    [Fact]
    public async Task GetAll_KeysetPaginationAndCategoryFilter_ReturnsExpectedPages()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        var s1 = await CreateSubscriptionAsync(client, "Netflix", "Streaming", 15.99m, BillingCycle.Monthly, new DateOnly(2027, 1, 10));
        var s2 = await CreateSubscriptionAsync(client, "Spotify", "Streaming", 11.99m, BillingCycle.Monthly, new DateOnly(2027, 1, 15));
        var s3 = await CreateSubscriptionAsync(client, "GitHub", "DevTools", 10.00m, BillingCycle.Monthly, new DateOnly(2027, 1, 20));

        var page1 = await client.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>(
            "/api/v1/subscriptions?pageSize=2", JsonOptions);

        Assert.NotNull(page1);
        Assert.Equal(2, page1.Items.Count);
        Assert.True(page1.HasMore);
        Assert.Equal(s2.Id, page1.NextAfterId);

        var page2 = await client.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>(
            $"/api/v1/subscriptions?pageSize=2&afterId={page1.NextAfterId}", JsonOptions);

        Assert.NotNull(page2);
        Assert.Single(page2.Items);
        Assert.Equal(s3.Id, page2.Items[0].Id);
        Assert.False(page2.HasMore);
        Assert.Null(page2.NextAfterId);

        var filtered = await client.GetFromJsonAsync<PagedResponse<SubscriptionResponse>>(
            "/api/v1/subscriptions?category=streaming", JsonOptions);

        Assert.NotNull(filtered);
        Assert.Equal(2, filtered.Items.Count);
        Assert.Contains(filtered.Items, s => s.Id == s1.Id);
        Assert.Contains(filtered.Items, s => s.Id == s2.Id);
    }

    [Fact]
    public async Task GetBurnSummary_NormalizesMonthlyAndYearlySpend()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        await CreateSubscriptionAsync(client, "Netflix", "Streaming", 15.99m, BillingCycle.Monthly, new DateOnly(2027, 1, 10));
        await CreateSubscriptionAsync(client, "Amazon Prime", "Shopping", 120.00m, BillingCycle.Yearly, new DateOnly(2027, 6, 1));

        var summary = await client.GetFromJsonAsync<BurnSummaryResponse>("/api/v1/reports/summary", JsonOptions);

        Assert.NotNull(summary);
        Assert.Equal(2, summary.ActiveSubscriptionsCount);
        Assert.Equal(25.99m, summary.MonthlyBurn);
        Assert.Equal(311.88m, summary.YearlyBurn);
        Assert.Equal("Streaming", summary.ByCategory[0].Category);
    }

    [Fact]
    public async Task RenewalReminderWorker_IsIdempotent_AcrossRepeatedRuns()
    {
        await using var factory = new RenewgridApiFactory();
        using var client = factory.CreateClient();

        var dueSoon = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        await CreateSubscriptionAsync(client, "Netflix", "Streaming", 15.99m, BillingCycle.Monthly, dueSoon);

        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
        var worker = new RenewalReminderWorker(dbFactory, NullLogger<RenewalReminderWorker>.Instance);

        var firstRun = await worker.ProcessDueRemindersAsync(CancellationToken.None);
        var secondRun = await worker.ProcessDueRemindersAsync(CancellationToken.None);

        Assert.Equal(1, firstRun);
        Assert.Equal(0, secondRun);
    }

    private static async Task<SubscriptionResponse> CreateSubscriptionAsync(
        HttpClient client,
        string name,
        string category,
        decimal amount,
        BillingCycle cycle,
        DateOnly nextRenewalDate)
    {
        var response = await client.PostAsJsonAsync("/api/v1/subscriptions", new CreateSubscriptionRequest
        {
            Name = name,
            Category = category,
            Amount = amount,
            BillingCycle = cycle,
            NextRenewalDate = nextRenewalDate
        }, JsonOptions);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SubscriptionResponse>(JsonOptions))!;
    }
}