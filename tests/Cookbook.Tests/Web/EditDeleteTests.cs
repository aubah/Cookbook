using System.Net;
using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Core;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cookbook.Tests.Web;

public sealed class EditDeleteTests
{
    private static readonly DateTimeOffset T1 = TestRecipes.T0.AddDays(10);

    private static HttpClient Client(CookbookWebFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<string> BodyAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private static RecipeDraft UpdatedDraft()
    {
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Title = "Пиле на скара v2";
        draft.Servings = "2";
        draft.Tags = "скара, лято";
        draft.Ingredients = [new() { Key = "n1", Quantity = "500", Unit = "гр", Name = "пилешко" }];
        draft.Steps = [new() { Key = "t1", Text = "Grill hot." }, new() { Key = "t2", Text = "Serve." }];
        return draft;
    }

    [Fact]
    public async Task EditFormShowsStoredValuesAndThePasteReadOnly()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара", sourceText: "Original paste text");
        await factory.SeedAsync(recipe);

        using var response = await client.GetAsync(new Uri($"/recipes/{recipe.Id}/edit", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain($"action=\"/recipes/{recipe.Id}\"");
        html.ShouldContain("name=\"Title\" value=\"Пиле на скара\"");
        html.ShouldContain("name=\"Servings\" value=\"4\"");
        html.ShouldContain("name=\"PrepMinutes\" value=\"15\"");
        html.ShouldContain("value=\"1–2\"");
        html.ShouldContain("value=\"скилидка\"");
        html.ShouldContain("value=\"Marinade\"");
        html.ShouldContain(">Marinate.</textarea>");
        html.ShouldContain("value=\"Prep\"");
        html.ShouldContain("name=\"Tags\" value=\"grill, скара\"");
        html.ShouldContain("<pre class=\"source-text\">Original paste text</pre>");
        html.ShouldNotContain("name=\"SourceText\"");
        CreateRecipeTests.CountOf(html, "name=\"Ingredients.Index\"").ShouldBe(2);
    }

    [Fact]
    public async Task ValidUpdateReplacesChildrenAndKeepsCreatedAt()
    {
        var clock = new FixedTimeProvider(T1);
        await using var factory = new CookbookWebFactory(services => services.AddSingleton<TimeProvider>(clock));
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара");
        var other = TestRecipes.Valid("Other");
        await factory.SeedAsync(recipe, other);

        using var response = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(UpdatedDraft()));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe($"/recipes/{recipe.Id}");
        var stored = await LoadAsync(factory, recipe.Id);
        stored.Title.ShouldBe("Пиле на скара v2");
        stored.TitleKey.ShouldBe("пиле на скара v2");
        stored.SearchText.ShouldBe("пиле на скара v2\nпилешко\nскара\nлято");
        stored.Servings.ShouldBe(2);
        stored.Ingredients.Select(i => (i.Position, i.Quantity, i.Unit, i.Name)).ShouldBe([(0, 500m, "g", "пилешко")]);
        stored.Steps.OrderBy(s => s.Position).Select(s => s.Text).ShouldBe(["Grill hot.", "Serve."]);
        stored.Tags.Select(t => t.Name).Order(StringComparer.Ordinal).ShouldBe(["лято", "скара"]);
        stored.CreatedAt.ShouldBe(TestRecipes.T0);
        stored.UpdatedAt.ShouldBe(T1);

        // No orphans: only the other recipe's children remain besides the new ones.
        (await factory.QueryAsync(db => db.Set<Ingredient>().CountAsync(TestContext.Current.CancellationToken))).ShouldBe(1 + 2);
        (await factory.QueryAsync(db => db.Set<RecipeStep>().CountAsync(TestContext.Current.CancellationToken))).ShouldBe(2 + 2);
        (await factory.QueryAsync(db => db.Set<RecipeTag>().CountAsync(TestContext.Current.CancellationToken))).ShouldBe(2 + 2);
    }

    [Fact]
    public async Task UpdateCannotChangeSourceText()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара", sourceText: "Original paste text");
        await factory.SeedAsync(recipe);
        var fields = Forms.RecipeFields(UpdatedDraft());
        fields.Add(new("SourceText", "Tampered"));

        using var response = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", fields);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await LoadAsync(factory, recipe.Id)).SourceText.ShouldBe("Original paste text");
    }

    [Fact]
    public async Task UpdateValidationErrorIs422AndChangesNothing()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара", sourceText: "Original paste text");
        await factory.SeedAsync(recipe);
        var draft = UpdatedDraft();
        draft.Steps = [];

        using var response = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(draft));
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("Добавете поне една стъпка.");
        html.ShouldContain($"action=\"/recipes/{recipe.Id}\"");
        html.ShouldContain("value=\"Пиле на скара v2\"");
        html.ShouldContain("<pre class=\"source-text\">Original paste text</pre>");
        var stored = await LoadAsync(factory, recipe.Id);
        stored.Title.ShouldBe("Пиле на скара");
        stored.Ingredients.Count.ShouldBe(2);
        stored.UpdatedAt.ShouldBe(TestRecipes.T0);
    }

    [Fact]
    public async Task DeleteConfirmationThenDeleteRemovesRecipeAndChildren()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара");
        var other = TestRecipes.Valid("Other");
        await factory.SeedAsync(recipe, other);

        using var confirm = await client.GetAsync(new Uri($"/recipes/{recipe.Id}/delete", UriKind.Relative), TestContext.Current.CancellationToken);
        var html = await BodyAsync(confirm);
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Да се изтрие ли Пиле на скара? Това не може да бъде отменено.");
        html.ShouldContain($"action=\"/recipes/{recipe.Id}/delete\"");

        using var delete = await Forms.PostAsync(client, $"/recipes/{recipe.Id}/delete", []);

        delete.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        delete.Headers.Location!.OriginalString.ShouldBe("/");
        (await factory.QueryAsync(db => db.Recipes.Select(r => r.Id).ToListAsync(TestContext.Current.CancellationToken))).ShouldBe([other.Id]);
        (await factory.QueryAsync(db => db.Set<Ingredient>().CountAsync(i => i.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
        (await factory.QueryAsync(db => db.Set<RecipeStep>().CountAsync(s => s.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
        (await factory.QueryAsync(db => db.Set<RecipeTag>().CountAsync(t => t.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task DeleteWithoutAntiforgeryTokenIs400AndKeepsTheRecipe()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара");
        await factory.SeedAsync(recipe);

        using var response = await Forms.PostAsync(client, $"/recipes/{recipe.Id}/delete", [], antiforgery: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(1);
    }

    [Fact]
    public async Task DetailsLinksToEditAndDelete()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара");
        await factory.SeedAsync(recipe);

        var html = await client.GetStringAsync(new Uri($"/recipes/{recipe.Id}", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain($"href=\"/recipes/{recipe.Id}/edit\"");
        html.ShouldContain($"href=\"/recipes/{recipe.Id}/delete\"");
    }

    [Theory]
    [InlineData("GET", "/recipes/999/edit")]
    [InlineData("POST", "/recipes/999")]
    [InlineData("GET", "/recipes/999/delete")]
    [InlineData("POST", "/recipes/999/delete")]
    [InlineData("GET", "/recipes/999")]
    public async Task UnknownIdIs404(string method, string path)
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        using var response = method == "GET"
            ? await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken)
            : await Forms.PostAsync(client, path, Forms.RecipeFields(UpdatedDraft()));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreatingADuplicateTitleWarnsUntilConfirmed()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var existing = TestRecipes.Valid("пиле на  СКАРА");
        await factory.SeedAsync(existing);
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Title = "Пиле на скара";

        using var warned = await Forms.PostAsync(client, "/recipes", Forms.RecipeFields(draft));
        var html = await BodyAsync(warned);

        warned.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("Вече има рецепта с име „пиле на  СКАРА“.");
        html.ShouldContain($"href=\"/recipes/{existing.Id}\"");
        html.ShouldContain("name=\"confirmDuplicate\" value=\"true\"");
        html.ShouldContain("Запази въпреки това");
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(1);

        var confirmed = Forms.RecipeFields(draft);
        confirmed.Add(new("confirmDuplicate", "true"));
        using var saved = await Forms.PostAsync(client, "/recipes", confirmed);

        saved.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(2);
    }

    [Fact]
    public async Task DuplicateWarningKeepsTheSourceTextOnCreate()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        await factory.SeedAsync(TestRecipes.Valid("Пиле на скара"));
        var fields = Forms.RecipeFields(RecipeValidatorTests.ValidDraft());
        fields.Add(new("SourceText", "The paste"));

        using var warned = await Forms.PostAsync(client, "/recipes", fields);
        var html = await BodyAsync(warned);

        warned.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("<input type=\"hidden\" name=\"SourceText\" value=\"The paste\" />");
    }

    [Fact]
    public async Task UpdatingWithoutChangingTheTitleNeverWarns()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Пиле на скара");
        var twin = TestRecipes.Valid("Пиле на скара");
        await factory.SeedAsync(recipe, twin);
        var draft = UpdatedDraft();
        draft.Title = "  ПИЛЕ на скара ";

        using var response = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(draft));

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
    }

    [Fact]
    public async Task RenamingToAnExistingTitleWarnsUntilConfirmed()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var recipe = TestRecipes.Valid("Кебапчета");
        var existing = TestRecipes.Valid("Пиле на скара");
        await factory.SeedAsync(recipe, existing);
        var draft = UpdatedDraft();
        draft.Title = "пиле на скара";

        using var warned = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(draft));
        var html = await BodyAsync(warned);

        warned.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("Вече има рецепта с име „Пиле на скара“.");
        html.ShouldContain($"href=\"/recipes/{existing.Id}\"");
        (await LoadAsync(factory, recipe.Id)).Title.ShouldBe("Кебапчета");

        var confirmed = Forms.RecipeFields(draft);
        confirmed.Add(new("confirmDuplicate", "true"));
        using var saved = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", confirmed);

        saved.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await LoadAsync(factory, recipe.Id)).Title.ShouldBe("пиле на скара");
    }

    private static Task<Recipe> LoadAsync(CookbookWebFactory factory, int id) =>
        factory.QueryAsync(db => db.Recipes
            .Include(r => r.Ingredients).Include(r => r.Steps).Include(r => r.Tags)
            .SingleAsync(r => r.Id == id, TestContext.Current.CancellationToken));
}
