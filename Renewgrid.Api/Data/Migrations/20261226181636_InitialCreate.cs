using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renewgrid.Api.Data.Migrations;

/// <inheritdoc />
public partial class _20261226181636_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Subscriptions",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                Category = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                Amount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                BillingCycle = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                NextRenewalDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Subscriptions", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PriceChanges",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SubscriptionId = table.Column<int>(type: "INTEGER", nullable: false),
                OldAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                NewAmount = table.Column<decimal>(type: "TEXT", precision: 18, scale: 2, nullable: false),
                EffectiveDate = table.Column<DateOnly>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PriceChanges", x => x.Id);
                table.ForeignKey(
                    name: "FK_PriceChanges_Subscriptions_SubscriptionId",
                    column: x => x.SubscriptionId,
                    principalTable: "Subscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ReminderLogs",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                SubscriptionId = table.Column<int>(type: "INTEGER", nullable: false),
                BillingPeriodDate = table.Column<DateOnly>(type: "TEXT", nullable: false),
                SentAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Channel = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReminderLogs", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReminderLogs_Subscriptions_SubscriptionId",
                    column: x => x.SubscriptionId,
                    principalTable: "Subscriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_PriceChanges_SubscriptionId_EffectiveDate",
            table: "PriceChanges",
            columns: new[] { "SubscriptionId", "EffectiveDate" });

        migrationBuilder.CreateIndex(
            name: "IX_ReminderLogs_SubscriptionId_BillingPeriodDate",
            table: "ReminderLogs",
            columns: new[] { "SubscriptionId", "BillingPeriodDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Subscriptions_IsActive_NextRenewalDate",
            table: "Subscriptions",
            columns: new[] { "IsActive", "NextRenewalDate" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "PriceChanges");

        migrationBuilder.DropTable(
            name: "ReminderLogs");

        migrationBuilder.DropTable(
            name: "Subscriptions");
    }
}
