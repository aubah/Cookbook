using Cookbook.Core.Editing;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Core;

namespace Cookbook.Tests.Infrastructure;

/// <summary>Recipes built the way the app builds them (TitleKey, SearchText and positions set by ApplyTo).</summary>
internal static class TestRecipes
{
    public static readonly DateTimeOffset T0 = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    public static Recipe Valid(string title, string? sourceText = null, DateTimeOffset? createdAt = null) =>
        Build(RecipeValidatorTests.ValidDraft(), title, sourceText, createdAt);

    /// <summary>A recipe with the given ingredient names and tags; description "Juicy." and step "Grill 20 minutes.".</summary>
    public static Recipe With(string title, string[] ingredients, string tags, DateTimeOffset? createdAt = null)
    {
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Tags = tags;
        draft.Ingredients = ingredients.Select((name, i) => new IngredientDraft { Key = $"i{i}", Name = name }).ToList();
        return Build(draft, title, null, createdAt);
    }

    private static Recipe Build(RecipeDraft draft, string title, string? sourceText, DateTimeOffset? createdAt)
    {
        draft.Title = title;
        var content = RecipeValidator.Validate(draft).Content ?? throw new InvalidOperationException("invalid test draft");
        var recipe = new Recipe { Title = title, SourceText = sourceText, CreatedAt = createdAt ?? T0, UpdatedAt = createdAt ?? T0 };
        content.ApplyTo(recipe);
        return recipe;
    }
}
