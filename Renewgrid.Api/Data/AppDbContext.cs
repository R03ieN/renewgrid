using Microsoft.EntityFrameworkCore;
using Renewgrid.Api.Models;

namespace Renewgrid.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<PriceChange> PriceChanges => Set<PriceChange>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.Property(s => s.Name).HasMaxLength(120);
            entity.Property(s => s.Category).HasMaxLength(60);
            entity.Property(s => s.Amount).HasPrecision(18, 2);
            entity.Property(s => s.BillingCycle).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(s => new { s.IsActive, s.NextRenewalDate });
        });

        modelBuilder.Entity<PriceChange>(entity =>
        {
            entity.Property(p => p.OldAmount).HasPrecision(18, 2);
            entity.Property(p => p.NewAmount).HasPrecision(18, 2);

            entity.HasOne(p => p.Subscription)
                  .WithMany(s => s.PriceChanges)
                  .HasForeignKey(p => p.SubscriptionId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(p => new { p.SubscriptionId, p.EffectiveDate });
        });

        modelBuilder.Entity<ReminderLog>(entity =>
        {
            entity.Property(r => r.Channel).HasMaxLength(40);

            entity.HasOne(r => r.Subscription)
                  .WithMany(s => s.ReminderLogs)
                  .HasForeignKey(r => r.SubscriptionId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(r => new { r.SubscriptionId, r.BillingPeriodDate })
                  .IsUnique();
        });
    }
}
