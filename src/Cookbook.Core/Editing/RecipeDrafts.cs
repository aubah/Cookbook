using System.Globalization;
using Cookbook.Core.Recipes;
using Cookbook.Core.Text;

namespace Cookbook.Core.Editing;

/// <summary>The editor's values for a stored recipe (SPEC §6.4, edit); units in their Bulgarian form (§4.1). Rows follow <c>Position</c>; rows get no keys.</summary>
public static class RecipeDrafts
{
    public static RecipeDraft FromRecipe(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return new RecipeDraft
        {
            Title = recipe.Title,
            Description = recipe.Description,
            Servings = Number(recipe.Servings),
            PrepMinutes = Number(recipe.PrepMinutes),
            CookMinutes = Number(recipe.CookMinutes),
            TotalMinutes = Number(recipe.TotalMinutes),
            Tags = string.Join(", ", recipe.Tags.Select(t => t.Name)),
            Notes = recipe.Notes,
            Ingredients = recipe.Ingredients
                .OrderBy(i => i.Position)
                .Select(i => new IngredientDraft
                {
                    Group = i.GroupName,
                    Quantity = QuantityText.Format(i.Quantity, i.QuantityMax),
                    Unit = UnitNormalizer.Display(i.Unit),
                    Name = i.Name,
                    Note = i.Note,
                })
                .ToList(),
            Steps = recipe.Steps
                .OrderBy(s => s.Position)
                .Select(s => new StepDraft { Section = s.Section, Text = s.Text })
                .ToList(),
        };
    }

    private static string? Number(int? value) => value?.ToString(CultureInfo.InvariantCulture);
}
