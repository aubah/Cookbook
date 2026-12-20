using Cookbook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Web.Startup;

internal static partial class DatabaseStartup
{
    public static string GetConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString("Cookbook")
        ?? throw new InvalidOperationException("Connection string 'Cookbook' is not configured.");

    /// <summary>Creates the SQLite data directory if needed and applies pending migrations before serving (SPEC §2.1).</summary>
    public static async Task MigrateDatabaseAsync(this WebApplication app)
    {
        EnsureDataDirectory(GetConnectionString(app.Configuration));

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CookbookDbContext>();
        LogApplyingMigrations(app.Logger);
        await db.Database.MigrateAsync();
        LogMigrationsApplied(app.Logger);
    }

    private static void EnsureDataDirectory(string connectionString)
    {
        var csb = new SqliteConnectionStringBuilder(connectionString);
        if (csb.Mode == SqliteOpenMode.Memory || csb.DataSource is "" or ":memory:")
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(csb.DataSource));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying database migrations")]
    private static partial void LogApplyingMigrations(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private static partial void LogMigrationsApplied(ILogger logger);
}
