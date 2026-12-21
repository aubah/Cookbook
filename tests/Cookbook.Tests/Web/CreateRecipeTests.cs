using System.Net;
using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Core;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cookbook.Tests.Web;

public sealed class CreateRecipeTests
{
    private static HttpClient NoRedirectClient(CookbookWebFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task NewRecipePageRendersEmptyEditorWithOneRowEach()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/recipes/new", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("action=\"/recipes\"");
        html.ShouldContain("name=\"__RequestVerificationToken\"");
        CountOf(html, "name=\"Ingredients.Index\"").ShouldBe(1);
        CountOf(html, "name=\"Steps.Index\"").ShouldBe(1);
    }

    [Fact]
    public async Task ValidPostRedirectsAndStoresNormalizedRecipe()
    {
        var now = new DateTimeOffset(2026, 5, 4, 3, 2, 1, TimeSpan.Zero);
        await using var factory = new CookbookWebFactory(services => services.AddSingleton<TimeProvider>(new FixedTimeProvider(now)));
        using var client = NoRedirectClient(factory);

        using var response = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(RecipeValidatorTests.ValidDraft()));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        var recipe = await LoadSingleAsync(factory);
        response.Headers.Location!.OriginalString.ShouldBe($"/recipes/{recipe.Id}");
        recipe.Title.ShouldBe("Пиле на скара");
        recipe.TitleKey.ShouldBe("пиле на скара");
        recipe.SearchText.ShouldBe("пиле на скара\nolive oil\ngarlic\ngrill\nскара");
        recipe.SourceText.ShouldBeNull();
        recipe.Servings.ShouldBe(4);
        recipe.Ingredients.OrderBy(i => i.Position)
            .Select(i => (i.Position, i.GroupName, i.Quantity, i.QuantityMax, i.Unit, i.Name, i.Note))
            .ShouldBe([(0, "Marinade", 2m, null, "tbsp", "olive oil", null), (1, null, 1m, 2m, "clove", "garlic", "crushed")]);
        recipe.Steps.OrderBy(s => s.Position).Select(s => (s.Section, s.Text))
            .ShouldBe([("Prep", "Marinate."), (null, "Grill 20 minutes.")]);
        recipe.Tags.Select(t => t.Name).Order(StringComparer.Ordinal).ShouldBe(["grill", "скара"]);
        recipe.CreatedAt.ShouldBe(now);
        recipe.UpdatedAt.ShouldBe(now);
    }

    [Fact]
    public async Task RowsWithKeyGapsKeepPostedOrderAndBlankRowsAreDropped()
    {
        await using var factory = new CookbookWebFactory();
        using var client = NoRedirectClient(factory);
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Ingredients =
        [
            new() { Key = "z9", Name = "first" },
            new() { Key = "k2" },
            new() { Key = "a0", Name = "second" },
            new() { Key = "m5", Name = "third" },
        ];

        using var response = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(draft));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        var recipe = await LoadSingleAsync(factory);
        recipe.Ingredients.OrderBy(i => i.Position).Select(i => (i.Position, i.Name))
            .ShouldBe([(0, "first"), (1, "second"), (2, "third")]);
    }

    [Theory]
    [InlineData("Title", "Заглавието е задължително.")]
    [InlineData("NoIngredients", "Добавете поне една съставка.")]
    [InlineData("NoSteps", "Добавете поне една стъпка.")]
    [InlineData("IngredientName", "Името е задължително.")]
    [InlineData("Quantity", "Количеството трябва да е число, дроб или диапазон")]
    [InlineData("StepText", "Текстът на стъпката е задължителен.")]
    [InlineData("Servings0", "Полето „Порции“ трябва да е цяло число от 1 до 1000.")]
    [InlineData("Minutes", "Полето „Общо (мин)“ трябва да е цяло число от 0 до 10080.")]
    [InlineData("Tags", "Най-много 20 етикета.")]
    [InlineData("LongTitle", "Полето „Заглавие“ трябва да е най-много 200 знака.")]
    public async Task InvalidPostIs422WithMessageKeepsValuesAndStoresNothing(string rule, string message)
    {
        await using var factory = new CookbookWebFactory();
        using var client = NoRedirectClient(factory);
        var draft = RecipeValidatorTests.ValidDraft();
        RecipeValidatorTests.Break(draft, rule);

        using var response = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(draft));
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain(message);
        html.ShouldContain("<html");
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);

        // Typed values survive the re-render, including rows.
        if (rule is not ("NoSteps" or "StepText"))
        {
            html.ShouldContain(">Marinate.</textarea>");
        }

        if (rule is not ("NoIngredients" or "IngredientName" or "LongIngredientName"))
        {
            html.ShouldContain("value=\"olive oil\"");
        }

        if (rule != "Tags")
        {
            html.ShouldContain("value=\"Grill, скара\"");
        }
    }

    [Fact]
    public async Task InvalidQuantityTextIsShownBackAsTyped()
    {
        await using var factory = new CookbookWebFactory();
        using var client = NoRedirectClient(factory);
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Ingredients[0].Quantity = "a lot";
        draft.Servings = "four";

        using var response = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(draft));
        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        html.ShouldContain("value=\"a lot\"");
        html.ShouldContain("value=\"four\"");
    }

    [Fact]
    public async Task PostWithoutAntiforgeryTokenIs400()
    {
        await using var factory = new CookbookWebFactory();
        using var client = NoRedirectClient(factory);

        using var response = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(RecipeValidatorTests.ValidDraft()), antiforgery: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    private static Task<Recipe> LoadSingleAsync(CookbookWebFactory factory) =>
        factory.QueryAsync(db => db.Recipes
            .Include(r => r.Ingredients).Include(r => r.Steps).Include(r => r.Tags)
            .SingleAsync(TestContext.Current.CancellationToken));

    internal static int CountOf(string text, string value)
    {
        var count = 0;
        for (var i = text.IndexOf(value, StringComparison.Ordinal); i >= 0; i = text.IndexOf(value, i + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
