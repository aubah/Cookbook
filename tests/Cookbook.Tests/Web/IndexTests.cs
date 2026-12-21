using System.Net;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed class IndexTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    [Fact(DisplayName = "Index_ShowsSeededRecipe")]
    public async Task ShowsSeededRecipe()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        await factory.SeedAsync(new Recipe { Title = "Пиле на скара", CreatedAt = T0, UpdatedAt = T0 });

        var (status, html) = await GetAsync(client, "/");

        status.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Пиле на скара");
        html.ShouldNotContain("Все още няма рецепти.");
    }

    [Fact(DisplayName = "Index_EmptyState")]
    public async Task EmptyState()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var (status, html) = await GetAsync(client, "/");

        status.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Все още няма рецепти. Поставете една.");
        html.ShouldNotContain("class=\"recipes\"");
    }

    [Fact(DisplayName = "Index_NewestFirst")]
    public async Task NewestFirst()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        await factory.SeedAsync(
            new Recipe { Title = "Older ribs", CreatedAt = T0, UpdatedAt = T0 },
            new Recipe { Title = "Newer kebapche", CreatedAt = T0.AddDays(1), UpdatedAt = T0.AddDays(1) });

        var (_, html) = await GetAsync(client, "/");

        var newer = html.IndexOf("Newer kebapche", StringComparison.Ordinal);
        var older = html.IndexOf("Older ribs", StringComparison.Ordinal);
        newer.ShouldBeGreaterThanOrEqualTo(0);
        older.ShouldBeGreaterThan(newer);
    }

    [Fact(DisplayName = "Index_LayoutHasHtmxAntiforgeryAndNav")]
    public async Task LayoutHasHtmxAntiforgeryAndNav()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var (_, html) = await GetAsync(client, "/");

        html.ShouldContain("/lib/htmx/htmx.min.js");
        html.ShouldContain("name=\"antiforgery-token\"");
        html.ShouldContain("href=\"/paste\"");
        html.ShouldContain("href=\"/recipes/new\"");
    }

    private static async Task<(HttpStatusCode Status, string Html)> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
