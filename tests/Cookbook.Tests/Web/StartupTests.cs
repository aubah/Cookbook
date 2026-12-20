using Cookbook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Tests.Web;

public sealed class StartupTests
{
    [Fact(DisplayName = "Startup_AppliesMigrations")]
    public async Task AppliesMigrations()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var applied = await factory.QueryAsync(db => db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));

        applied.ShouldContain(m => m.EndsWith("_Initial", StringComparison.Ordinal));
    }
}
