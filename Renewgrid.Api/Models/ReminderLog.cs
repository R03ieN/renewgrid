namespace Renewgrid.Api.Models;

public class ReminderLog
{
    public int Id { get; set; }
    public int SubscriptionId { get; set; }
    public DateOnly BillingPeriodDate { get; set; }
    public DateTime SentAtUtc { get; set; }
    public required string Channel { get; set; }
    public Subscription Subscription { get; set; } = null!;
}
