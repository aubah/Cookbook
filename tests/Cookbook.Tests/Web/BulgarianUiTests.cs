using System.Net;
using Cookbook.Core.Editing;
using Cookbook.Core.Parsing;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Core;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.12: the whole UI is Bulgarian; units are shown in their §4.1 display form.</summary>
public sealed class BulgarianUiTests
{
    private static readonly WebApplicationFactoryClientOptions NoRedirects = new() { AllowAutoRedirect = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<string> GetAsync(HttpClient client, string path) =>
        client.GetStringAsync(new Uri(path, UriKind.Relative), Ct);

    [Fact]
    public async Task DetailsAndPublicPagesShowBulgarianUnitsFactsAndHeadings()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = DetailsTests.SampleRecipe();
        await factory.SeedAsync(recipe);
        using var share = await Forms.PostAsync(client, $"/recipes/{recipe.Id}/share", []);
        var token = (await factory.QueryAsync(db => db.Recipes.SingleAsync(Ct))).ShareToken;

        foreach (var html in new[] { await GetAsync(client, $"/recipes/{recipe.Id}"), await GetAsync(client, $"/s/{token}") })
        {
            html.ShouldContain("1.5 с.л. olive oil");
            html.ShouldContain("1–2 скилидка garlic (crushed)");
            html.ShouldContain("Порции: 4 · Подготовка 15 мин · Готвене 1 ч 15 мин");
            html.ShouldContain(">Съставки</h2>");
            html.ShouldContain(">Стъпки</h2>");
            html.ShouldContain(">Бележки</h2>");
            html.ShouldContain("<html lang=\"bg\"");
            html.ShouldNotContain("tbsp");
        }
    }

    [Fact]
    public async Task EditorShowsBulgarianUnitsAndSavingUnchangedKeepsTheCodes()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Пиле");
        await factory.SeedAsync(recipe);

        var editor = await GetAsync(client, $"/recipes/{recipe.Id}/edit");
        var draft = RecipeDrafts.FromRecipe(recipe);
        var key = 0;
        foreach (var row in draft.Ingredients) { row.Key = $"i{key++}"; }
        foreach (var row in draft.Steps) { row.Key = $"s{key++}"; }
        using var save = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(draft));
        var units = await factory.QueryAsync(db => db.Set<Ingredient>().OrderBy(i => i.Position).Select(i => i.Unit).ToListAsync(Ct));

        editor.ShouldContain("value=\"с.л.\"");
        editor.ShouldContain("value=\"скилидка\"");
        editor.ShouldNotContain("value=\"tbsp\"");
        save.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        units.ShouldBe(["tbsp", "clove"]);
    }

    [Fact]
    public async Task ParsedPrefillShowsBulgarianUnits()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        factory.Parser.Result = new ParseResult.Success(
            [ParsedRecipeDraftsTests.Grilled() with { Ingredients = [new ParsedIngredient(null, 1m, null, "tsp", "salt", null)] }]);

        using var response = await Forms.PostAsync(client, "/paste", [new("sourceText", "recipe text")]);
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("value=\"ч.л.\"");
    }

    [Fact]
    public async Task LayoutIsBulgarianWithBulgarianNav()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);

        var html = await GetAsync(client, "/");

        html.ShouldContain("<html lang=\"bg\"");
        html.ShouldContain("<title>Рецепти - Готварска книга</title>");
        html.ShouldContain(">Готварска книга</a>");
        html.ShouldContain(">Рецепти</a>");
        html.ShouldContain(">Постави рецепта</a>");
        html.ShouldContain(">Добави ръчно</a>");
        html.ShouldContain(">Настройки</a>");
    }

    public static TheoryData<string> EnglishUiFragments =>
    [
        "lang=\"en\"", ">Save<", ">Delete<", ">Edit<", ">Cancel<", ">Search<", ">Ingredients<", ">Steps<", ">Notes<",
        ">Share<", ">Copy<", "placeholder=\"Search", "placeholder=\"Group", "placeholder=\"Unit", "aria-label=\"Remove",
        "Sign in", "Log out", "Paste recipe", "Add manually", ">Settings<", "Serves ", "Source text", "No recipes",
        "Use this", "(untitled)", "Show tags", "Parse again", "Enter manually", "Save anyway", "This cannot be undone",
        "Username <input", "Password <input", "Pick the one",
    ];

    [Theory]
    [MemberData(nameof(EnglishUiFragments))]
    public void NoViewOrScriptKeepsAnEnglishLabel(string fragment)
    {
        var web = Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web");
        var files = Directory.GetFiles(Path.Combine(web, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Append(Path.Combine(web, "wwwroot", "js", "site.js"));

        foreach (var file in files)
        {
            File.ReadAllText(file).ShouldNotContain(fragment, Case.Sensitive, file);
        }
    }

    [Fact]
    public void SiteScriptSaysCopiedInBulgarian()
    {
        var js = File.ReadAllText(Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web", "wwwroot", "js", "site.js"));

        js.ShouldContain("\"Копирано\"");
        js.ShouldNotContain("\"Copied\"");
    }
}
