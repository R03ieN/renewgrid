using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace Renewgrid.Tests;

// Boots the real API against an isolated temporary SQLite database (with WAL + migrations) per test.
public sealed class RenewgridApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(
        Path.GetTempPath(), $"renewgrid-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_dbPath}");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        // Release pooled SQLite file handles before deleting the temporary database and WAL sidecars.
        SqliteConnection.ClearAllPools();

        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var file = _dbPath + suffix;
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}