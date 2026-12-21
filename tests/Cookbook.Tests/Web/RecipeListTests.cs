using Cookbook.Core.Recipes;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed class RecipeListTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RowsShowLinkTagsTotalTimeAndServings()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        var explicitTotal = new Recipe { Title = "Ribs", TotalMinutes = 240, PrepMinutes = 10, CookMinutes = 20, Servings = 6, CreatedAt = T0, UpdatedAt = T0 };
        explicitTotal.Tags.Add(new RecipeTag { Name = "bbq" });
        var computedTotal = new Recipe { Title = "Kebapche", PrepMinutes = 10, CookMinutes = 20, CreatedAt = T0.AddMinutes(1), UpdatedAt = T0 };
        var partialTimes = new Recipe { Title = "Salad", PrepMinutes = 7, CreatedAt = T0.AddMinutes(2), UpdatedAt = T0 };
        await factory.SeedAsync(explicitTotal, computedTotal, partialTimes);
        await factory.ShowTagsAsync(); // SPEC §6.10: tags are hidden by default

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain($"<a href=\"/recipes/{explicitTotal.Id}\">Ribs</a>");
        html.ShouldContain("4 ч");
        html.ShouldContain("Порции: 6");
        html.ShouldContain("bbq");
        html.ShouldContain("30 мин");
        html.ShouldNotContain("7 мин");
    }
}
