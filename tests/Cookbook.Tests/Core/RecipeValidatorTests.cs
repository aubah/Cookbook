using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;

namespace Cookbook.Tests.Core;

public sealed class RecipeValidatorTests
{
    internal static RecipeDraft ValidDraft() => new()
    {
        Title = "  Пиле на скара ",
        Description = "Juicy.",
        Servings = "4",
        PrepMinutes = "15",
        CookMinutes = "20",
        TotalMinutes = "",
        Tags = "Grill, скара",
        Notes = " ",
        Ingredients =
        [
            new() { Key = "b", Group = "Marinade", Quantity = "2", Unit = "с. л.", Name = "olive oil", Note = "" },
            new() { Key = "x" },
            new() { Key = "a", Quantity = "1-2", Unit = "скилидки", Name = "garlic", Note = "crushed" },
        ],
        Steps =
        [
            new() { Key = "s1", Section = "Prep", Text = "Marinate." },
            new() { Key = "s2", Section = " ", Text = " " },
            new() { Key = "s3", Text = "Grill 20 minutes." },
        ],
    };

    [Fact]
    public void ValidDraftProducesNormalizedContentAndDropsBlankRows()
    {
        var result = RecipeValidator.Validate(ValidDraft());

        result.Errors.ShouldBeEmpty();
        var content = result.Content.ShouldNotBeNull();
        content.Title.ShouldBe("Пиле на скара");
        content.Servings.ShouldBe(4);
        content.TotalMinutes.ShouldBeNull();
        content.Notes.ShouldBeNull();
        content.Tags.ShouldBe(["grill", "скара"]);
        content.Ingredients.ShouldBe(
        [
            new IngredientContent("Marinade", 2m, null, "tbsp", "olive oil", null),
            new IngredientContent(null, 1m, 2m, "clove", "garlic", "crushed"),
        ]);
        content.Steps.ShouldBe([new StepContent("Prep", "Marinate."), new StepContent(null, "Grill 20 minutes.")]);
    }

    [Fact]
    public void ApplyToSetsFieldsChildrenInOrderAndKeys()
    {
        var content = RecipeValidator.Validate(ValidDraft()).Content.ShouldNotBeNull();
        var recipe = new Recipe { Title = "old" };
        recipe.Ingredients.Add(new Ingredient { Name = "stale" });

        content.ApplyTo(recipe);

        recipe.Title.ShouldBe("Пиле на скара");
        recipe.TitleKey.ShouldBe("пиле на скара");
        recipe.SearchText.ShouldBe("пиле на скара\nolive oil\ngarlic\ngrill\nскара");
        recipe.Ingredients.Select(i => (i.Position, i.Name)).ShouldBe([(0, "olive oil"), (1, "garlic")]);
        recipe.Steps.Select(s => (s.Position, s.Text)).ShouldBe([(0, "Marinate."), (1, "Grill 20 minutes.")]);
        recipe.Tags.Select(t => t.Name).ShouldBe(["grill", "скара"]);
        recipe.Servings.ShouldBe(4);
        recipe.PrepMinutes.ShouldBe(15);
        recipe.CookMinutes.ShouldBe(20);
    }

    [Theory]
    [InlineData("Title", "Title")]
    [InlineData("Servings0", "Servings")]
    [InlineData("ServingsText", "Servings")]
    [InlineData("Minutes", "TotalMinutes")]
    [InlineData("NoIngredients", "Ingredients")]
    [InlineData("NoSteps", "Steps")]
    [InlineData("IngredientName", "Ingredients[b].Name")]
    [InlineData("Quantity", "Ingredients[b].Quantity")]
    [InlineData("StepText", "Steps[s1].Text")]
    [InlineData("Tags", "Tags")]
    [InlineData("LongTag", "Tags")]
    [InlineData("LongTitle", "Title")]
    [InlineData("LongDescription", "Description")]
    [InlineData("LongNotes", "Notes")]
    [InlineData("LongUnit", "Ingredients[b].Unit")]
    [InlineData("LongGroup", "Ingredients[b].Group")]
    [InlineData("LongNote", "Ingredients[b].Note")]
    [InlineData("LongIngredientName", "Ingredients[b].Name")]
    [InlineData("LongSection", "Steps[s1].Section")]
    [InlineData("LongStep", "Steps[s1].Text")]
    public void EachRuleRejects(string rule, string field)
    {
        var draft = ValidDraft();
        Break(draft, rule);

        var result = RecipeValidator.Validate(draft);

        result.IsValid.ShouldBeFalse();
        result.Content.ShouldBeNull();
        result.Errors.Keys.ShouldContain(field);
    }

    [Fact]
    public void LimitsAreInclusive()
    {
        var draft = ValidDraft();
        draft.Title = new string('t', 200);
        draft.Servings = "1000";
        draft.TotalMinutes = "10080";
        draft.PrepMinutes = "0";
        draft.Tags = string.Join(',', Enumerable.Range(1, 20).Select(i => $"tag{i}"));

        RecipeValidator.Validate(draft).Errors.ShouldBeEmpty();
    }

    internal static void Break(RecipeDraft draft, string rule)
    {
        switch (rule)
        {
            case "Title": draft.Title = "   "; break;
            case "LongTitle": draft.Title = new string('t', 201); break;
            case "Servings0": draft.Servings = "0"; break;
            case "ServingsText": draft.Servings = "four"; break;
            case "Minutes": draft.TotalMinutes = "10081"; break;
            case "NoIngredients": draft.Ingredients = [new() { Key = "z" }]; break;
            case "NoSteps": draft.Steps = []; break;
            case "IngredientName": draft.Ingredients[0].Name = " "; break;
            case "Quantity": draft.Ingredients[0].Quantity = "a lot"; break;
            case "StepText": draft.Steps[0].Text = ""; break;
            case "Tags": draft.Tags = string.Join(',', Enumerable.Range(1, 21).Select(i => $"tag{i}")); break;
            case "LongTag": draft.Tags = new string('x', 41); break;
            case "LongDescription": draft.Description = new string('d', 2001); break;
            case "LongNotes": draft.Notes = new string('n', 4001); break;
            case "LongUnit": draft.Ingredients[0].Unit = new string('u', 31); break;
            case "LongGroup": draft.Ingredients[0].Group = new string('g', 101); break;
            case "LongNote": draft.Ingredients[0].Note = new string('n', 201); break;
            case "LongIngredientName": draft.Ingredients[0].Name = new string('n', 201); break;
            case "LongSection": draft.Steps[0].Section = new string('s', 101); break;
            case "LongStep": draft.Steps[0].Text = new string('s', 2001); break;
            default: throw new ArgumentOutOfRangeException(nameof(rule), rule, null);
        }
    }
}
