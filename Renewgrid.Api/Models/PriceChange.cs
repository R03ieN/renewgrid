namespace Renewgrid.Api.Models;

public class PriceChange
{
    public int Id { get; set; }
    public int SubscriptionId { get; set; }
    public decimal OldAmount { get; set; }
    public decimal NewAmount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public Subscription Subscription { get; set; } = null!;
}
