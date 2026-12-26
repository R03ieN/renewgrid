namespace Renewgrid.Api.Models;

public class Subscription
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Category { get; set; }
    public decimal Amount { get; set; }
    public BillingCycle BillingCycle { get; set; }
    public DateOnly NextRenewalDate { get; set; }
    public bool IsActive { get; set; } = true;
    public List<PriceChange> PriceChanges { get; set; } = [];
    public List<ReminderLog> ReminderLogs { get; set; } = [];
}