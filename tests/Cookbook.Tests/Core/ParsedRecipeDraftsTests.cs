using Cookbook.Core.Editing;
using Cookbook.Core.Parsing;

namespace Cookbook.Tests.Core;

public sealed class ParsedRecipeDraftsTests
{
    internal static ParsedRecipe Grilled(string title = "Пиле на скара") => new(
        title,
        "Juicy.",
        4,
        15,
        null,
        35,
        [
            new ParsedIngredient("Marinade", 1.5m, null, "с.л.", "olive oil", null),
            new ParsedIngredient(null, 1m, 2m, "cloves", "garlic", "crushed"),
            new ParsedIngredient(null, null, null, null, "salt", "to taste"),
        ],
        [new ParsedStep("Prep", "Mix the marinade."), new ParsedStep(null, "Grill.")],
        ["Grill", " скара", "grill"],
        "Rest it.");

    [Fact]
    public void MapsEveryFieldWithNormalizedUnitsFormattedQuantitiesAndTags()
    {
        var draft = ParsedRecipeDrafts.ToDraft(Grilled());

        draft.Title.ShouldBe("Пиле на скара");
        draft.Description.ShouldBe("Juicy.");
        draft.Servings.ShouldBe("4");
        draft.PrepMinutes.ShouldBe("15");
        draft.CookMinutes.ShouldBeNull();
        draft.TotalMinutes.ShouldBe("35");
        draft.Notes.ShouldBe("Rest it.");
        draft.Tags.ShouldBe("grill, скара");
        draft.Ingredients.Select(i => (i.Group, i.Quantity, i.Unit, i.Name, i.Note)).ShouldBe(
        [
            ("Marinade", "1.5", "с.л.", "olive oil", null),
            (null, "1–2", "скилидка", "garlic", "crushed"),
            (null, "", null, "salt", "to taste"),
        ]);
        draft.Steps.Select(s => (s.Section, s.Text)).ShouldBe([("Prep", "Mix the marinade."), (null, "Grill.")]);
    }

    [Fact]
    public void OutOfRangeValuesAreKeptSoValidationFlagsThem()
    {
        var parsed = Grilled() with { Servings = 0, Ingredients = [new ParsedIngredient(null, 2m, 1m, "g", null, null)] };

        var draft = ParsedRecipeDrafts.ToDraft(parsed);

        draft.Servings.ShouldBe("0");
        draft.Ingredients.Single().Quantity.ShouldBe("2–1");
        var errors = RecipeValidator.Validate(draft).Errors;
        errors.Keys.ShouldContain("Servings");
        errors.Keys.ShouldContain(k => k.EndsWith(".Name", StringComparison.Ordinal));
        errors.Keys.ShouldContain(k => k.EndsWith(".Quantity", StringComparison.Ordinal));
    }

    [Fact]
    public void NullListsBecomeEmpty()
    {
        var parsed = new ParsedRecipe("T", null, null, null, null, null, null!, null!, null!, null);

        var draft = ParsedRecipeDrafts.ToDraft(parsed);

        draft.Ingredients.ShouldBeEmpty();
        draft.Steps.ShouldBeEmpty();
        draft.Tags.ShouldBe(string.Empty);
    }
}
