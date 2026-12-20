using Cookbook.Core.Parsing;
using Cookbook.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Cookbook.Tests.Infrastructure;

/// <summary>
/// Hosts the web app on a private SQLite in-memory database. The fixture keeps one connection open for its
/// lifetime so the shared-cache database survives; the app applies migrations on startup.
/// <see cref="IRecipeParser"/> is always replaced by <see cref="Parser"/>, so no test can reach the AI service.
/// </summary>
public sealed class CookbookWebFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString =
        $"Data Source=cookbook-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";

    private readonly Action<IServiceCollection>? _configureServices;

    public CookbookWebFactory(Action<IServiceCollection>? configureServices = null)
    {
        _configureServices = configureServices;
        Connection = new SqliteConnection(_connectionString);
        Connection.Open();
    }

    public SqliteConnection Connection { get; }

    public FakeRecipeParser Parser { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Cookbook", _connectionString);
        builder.ConfigureTestServices(services =>
        {
            _configureServices?.Invoke(services);
            services.AddSingleton<IRecipeParser>(Parser);
        });
    }

    public async Task<T> QueryAsync<T>(Func<CookbookDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<CookbookDbContext>());
    }

    public async Task SeedAsync(params object[] entities)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CookbookDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await Connection.DisposeAsync();
    }
}
