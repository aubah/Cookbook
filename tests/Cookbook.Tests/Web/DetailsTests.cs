using System.Net;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed class DetailsTests
{
    private static readonly DateTimeOffset T0 = new(2026, 7, 1, 9, 5, 0, TimeSpan.Zero);

    internal static Recipe SampleRecipe()
    {
        var recipe = new Recipe
        {
            Title = "Пиле на скара",
            Description = "Juicy grilled chicken.",
            Servings = 4,
            PrepMinutes = 15,
            CookMinutes = 75,
            Notes = "Rest 5 minutes.",
            SourceText = "Sure! Here is a recipe...",
            CreatedAt = T0,
            UpdatedAt = T0.AddHours(1),
        };
        recipe.Ingredients.Add(new Ingredient { Position = 0, GroupName = "Marinade", Quantity = 1.5m, Unit = "tbsp", Name = "olive oil" });
        recipe.Ingredients.Add(new Ingredient { Position = 1, GroupName = "Marinade", Quantity = 1m, QuantityMax = 2m, Unit = "clove", Name = "garlic", Note = "crushed" });
        recipe.Ingredients.Add(new Ingredient { Position = 2, Name = "salt", Note = "to taste" });
        recipe.Steps.Add(new RecipeStep { Position = 0, Section = "Prep", Text = "Mix the marinade." });
        recipe.Steps.Add(new RecipeStep { Position = 1, Section = "Prep", Text = "Marinate 1 hour." });
        recipe.Steps.Add(new RecipeStep { Position = 2, Section = "Grill", Text = "Grill until done." });
        recipe.Tags.Add(new RecipeTag { Name = "скара" });
        recipe.Tags.Add(new RecipeTag { Name = "chicken" });
        return recipe;
    }

    [Fact]
    public async Task ShowsAllPartsFormatted()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        var recipe = SampleRecipe();
        await factory.SeedAsync(recipe);
        await factory.ShowTagsAsync(); // SPEC §6.10: tags are hidden by default

        using var response = await client.GetAsync(new Uri($"/recipes/{recipe.Id}", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<h1>Пиле на скара</h1>");
        html.ShouldContain("Juicy grilled chicken.");
        html.ShouldContain("Порции: 4");
        html.ShouldContain("Подготовка 15 мин");
        html.ShouldContain("Готвене 1 ч 15 мин");
        html.ShouldNotContain("Total ");
        html.ShouldContain("1.5 с.л. olive oil");
        html.ShouldContain("1–2 скилидка garlic (crushed)");
        html.ShouldContain("salt (to taste)");
        CreateRecipeTests.CountOf(html, "<h3>Marinade</h3>").ShouldBe(1);
        CreateRecipeTests.CountOf(html, "<h3>Prep</h3>").ShouldBe(1);
        CreateRecipeTests.CountOf(html, "<h3>Grill</h3>").ShouldBe(1);
        html.IndexOf("Mix the marinade.", StringComparison.Ordinal)
            .ShouldBeLessThan(html.IndexOf("Grill until done.", StringComparison.Ordinal));
        html.ShouldContain("<ol");
        html.ShouldContain($"href=\"/?tag={Uri.EscapeDataString("скара")}\"");
        html.ShouldContain("href=\"/?tag=chicken\"");
        html.ShouldContain("Rest 5 minutes.");
        html.ShouldContain("Sure! Here is a recipe...");
        html.ShouldContain("2026-07-01 12:05"); // created, Europe/Sofia (UTC+3 in summer)
        html.ShouldContain("2026-07-01 13:05"); // updated
    }

    [Fact]
    public async Task StepNumbersContinueAcrossSections()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        var recipe = SampleRecipe();
        await factory.SeedAsync(recipe);

        var html = await client.GetStringAsync(new Uri($"/recipes/{recipe.Id}", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain("<ol start=\"3\">");
    }

    [Fact]
    public async Task UnknownIdIs404()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/recipes/999", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
