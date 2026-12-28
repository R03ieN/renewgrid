using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Renewgrid.Api.Data;
using Renewgrid.Api.Endpoints;
using Renewgrid.Api.Infrastructure;
using Renewgrid.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Built-in Minimal API validation, RFC 9457 ProblemDetails, and string-based enum JSON.
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Fail fast if the SQLite connection string is missing; use DbContextFactory for safe background worker access later.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContextFactory<AppDbContext>(options => options.UseSqlite(connectionString));

// Generate OpenAPI spec for Scalar UI in development.
builder.Services.AddOpenApi();

builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddHostedService<RenewalReminderWorker>();

var app = builder.Build();

// Apply pending EF Core migrations on startup and enable WAL mode for concurrent reads/writes.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
}

// Middleware runs before endpoints so unhandled errors and bare status codes return ProblemDetails JSON.
app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseHttpsRedirection();

// Expose OpenAPI JSON and interactive Scalar docs only in development.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// Register API route groups.
app.MapSubscriptionEndpoints();
app.MapReportEndpoints();

app.Run();

public partial class Program;