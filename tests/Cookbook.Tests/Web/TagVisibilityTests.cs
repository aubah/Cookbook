using System.Net;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.10: tags hidden by default, one app-wide "Show tags" setting, the editor always has Tags.</summary>
public sealed class TagVisibilityTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<(CookbookWebFactory Factory, Recipe Tagged)> SeededAsync()
    {
        var factory = new CookbookWebFactory();
        var tagged = TestRecipes.With("Beef Kebab", ["beef"], "bbq, скара", TestRecipes.T0);
        await factory.SeedAsync(tagged, TestRecipes.With("Shopska Salad", ["tomato"], "", TestRecipes.T0.AddMinutes(1)));
        return (factory, tagged);
    }

    private static Task<string> GetAsync(HttpClient client, string path) =>
        client.GetStringAsync(new Uri(path, UriKind.Relative), Ct);

    private static Task<HttpResponseMessage> SaveSettingAsync(HttpClient client, bool showTags) =>
        Forms.PostAsync(client, "/settings", showTags ? [new("showTags", "true")] : []);

    [Fact]
    public async Task TagsAreHiddenEverywhereByDefault()
    {
        var (factory, tagged) = await SeededAsync();
        await using var _ = factory;
        using var client = factory.CreateClient();
        using var htmx = new HttpRequestMessage(HttpMethod.Get, new Uri("/?q=e", UriKind.Relative));
        htmx.Headers.Add("HX-Request", "true");

        var list = await GetAsync(client, "/");
        var filtered = await GetAsync(client, "/?tag=bbq");
        var details = await GetAsync(client, $"/recipes/{tagged.Id}");
        using var partial = await client.SendAsync(htmx, Ct);
        var partialHtml = await partial.Content.ReadAsStringAsync(Ct);

        list.ShouldContain("Beef Kebab");
        list.ShouldNotContain("bbq");
        list.ShouldNotContain("tag-chip");
        filtered.ShouldContain("Beef Kebab");
        filtered.ShouldContain("Shopska Salad");
        filtered.ShouldNotContain("active-tag");
        filtered.ShouldNotContain("bbq");
        details.ShouldContain("<h1>Beef Kebab</h1>");
        details.ShouldNotContain("bbq");
        details.ShouldNotContain("скара");
        partialHtml.ShouldContain("Beef Kebab");
        partialHtml.ShouldNotContain("bbq");
    }

    [Fact]
    public async Task SearchStillMatchesTagTextWhileHidden()
    {
        var (factory, _) = await SeededAsync();
        await using var __ = factory;
        using var client = factory.CreateClient();

        var html = await GetAsync(client, "/?q=bbq");

        html.ShouldContain("Beef Kebab");
        html.ShouldNotContain("Shopska Salad");
    }

    [Fact]
    public async Task SettingTurnsTagsOnAndOffEverywhere()
    {
        var (factory, tagged) = await SeededAsync();
        await using var _ = factory;
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        (await GetAsync(client, "/settings")).ShouldNotContain("checked");

        using var on = await SaveSettingAsync(client, showTags: true);
        on.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        on.Headers.Location!.OriginalString.ShouldBe("/settings");
        (await GetAsync(client, "/settings")).ShouldContain("checked");
        var list = await GetAsync(client, "/");
        list.ShouldContain("bbq (1)");
        var filtered = await GetAsync(client, "/?tag=bbq");
        filtered.ShouldContain("Beef Kebab");
        filtered.ShouldNotContain("Shopska Salad");
        filtered.ShouldContain("active-tag");
        (await GetAsync(client, $"/recipes/{tagged.Id}")).ShouldContain("href=\"/?tag=bbq\"");

        using var off = await SaveSettingAsync(client, showTags: false);
        off.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await GetAsync(client, "/settings")).ShouldNotContain("checked");
        (await GetAsync(client, "/")).ShouldNotContain("bbq");
    }

    [Fact]
    public async Task SettingsPostWithoutAntiforgeryIs400()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        using var response = await Forms.PostAsync(client, "/settings", [new("showTags", "true")], antiforgery: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NavLinksToSettings()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        (await GetAsync(client, "/")).ShouldContain("href=\"/settings\"");
    }

    [Fact]
    public async Task EditorAlwaysShowsAndSavesTagsWhileHidden()
    {
        var (factory, tagged) = await SeededAsync();
        await using var _ = factory;
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        (await GetAsync(client, "/recipes/new")).ShouldContain("name=\"Tags\"");
        (await GetAsync(client, $"/recipes/{tagged.Id}/edit")).ShouldContain("name=\"Tags\" value=\"bbq, скара\"");
        using var manual = await Forms.PostAsync(client, "/paste/manual", [new("sourceText", "Some recipe text")]);
        (await manual.Content.ReadAsStringAsync(Ct)).ShouldContain("name=\"Tags\"");

        var draft = Core.RecipeValidatorTests.ValidDraft();
        draft.Title = "Tagged while hidden";
        draft.Tags = "grill";
        using var create = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(draft));

        create.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await factory.QueryAsync(db => db.Set<RecipeTag>().Select(t => t.Name).ToListAsync(Ct))).ShouldContain("grill");
    }

    [Fact]
    public async Task MigrationCreatesSettingsTable()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var tables = await factory.QueryAsync(db =>
            db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'").ToListAsync(Ct));

        tables.ShouldContain("Settings");
    }
}
