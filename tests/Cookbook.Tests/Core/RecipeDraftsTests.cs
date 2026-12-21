using Cookbook.Core.Editing;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Core;

public sealed class RecipeDraftsTests
{
    [Fact]
    public void RoundTripsThroughValidation()
    {
        var recipe = TestRecipes.Valid("Пиле на скара");

        var draft = RecipeDrafts.FromRecipe(recipe);
        var again = RecipeValidator.Validate(draft);

        again.Errors.ShouldBeEmpty();
        again.Content.ShouldBe(RecipeValidator.Validate(RecipeValidatorTests.ValidDraft()).Content, new ContentComparer());
        draft.Ingredients.Select(i => i.Quantity).ShouldBe(["2", "1–2"]);
        draft.Servings.ShouldBe("4");
        draft.TotalMinutes.ShouldBeNull();
        draft.Tags.ShouldBe("grill, скара");
    }

    [Fact]
    public void UnitsAreShownInTheirBulgarianForm() =>
        RecipeDrafts.FromRecipe(TestRecipes.Valid("x")).Ingredients.Select(i => i.Unit).ShouldBe(["с.л.", "скилидка"]);

    [Fact]
    public void RowsFollowPositionNotInsertionOrder()
    {
        var recipe = TestRecipes.Valid("x");
        var reversed = recipe.Ingredients.Reverse().ToList();
        recipe.Ingredients.Clear();
        foreach (var i in reversed)
        {
            recipe.Ingredients.Add(i);
        }

        RecipeDrafts.FromRecipe(recipe).Ingredients.Select(i => i.Name).ShouldBe(["olive oil", "garlic"]);
    }

    private sealed class ContentComparer : IEqualityComparer<RecipeContent?>
    {
        public bool Equals(RecipeContent? x, RecipeContent? y) =>
            x is not null && y is not null
            && x.Title == y.Title && x.Servings == y.Servings && x.PrepMinutes == y.PrepMinutes && x.CookMinutes == y.CookMinutes
            && x.TotalMinutes == y.TotalMinutes && x.Description == y.Description && x.Notes == y.Notes
            && x.Tags.SequenceEqual(y.Tags) && x.Ingredients.SequenceEqual(y.Ingredients) && x.Steps.SequenceEqual(y.Steps);

        public int GetHashCode(RecipeContent? obj) => 0;
    }
}
