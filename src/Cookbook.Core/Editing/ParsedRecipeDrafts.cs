using System.Globalization;
using Cookbook.Core.Parsing;
using Cookbook.Core.Text;

namespace Cookbook.Core.Editing;

/// <summary>
/// Prefills the editor from a parsed recipe (SPEC §6.4): units normalized and shown in Bulgarian (§4.1), quantities formatted, tags normalized and
/// joined. Wrong values (e.g. servings 0) are kept as text so validation flags them on save. Rows get no keys.
/// </summary>
public static class ParsedRecipeDrafts
{
    public static RecipeDraft ToDraft(ParsedRecipe recipe)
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
            Tags = string.Join(", ", TagNormalizer.Normalize(recipe.Tags ?? [])),
            Notes = recipe.Notes,
            Ingredients = (recipe.Ingredients ?? [])
                .Where(i => i is not null)
                .Select(i => new IngredientDraft
                {
                    Group = i.Group,
                    Quantity = i.Quantity is null && i.QuantityMax is not null
                        ? QuantityText.Format(i.QuantityMax, null)
                        : QuantityText.Format(i.Quantity, i.QuantityMax),
                    Unit = UnitNormalizer.Display(UnitNormalizer.Normalize(i.Unit)),
                    Name = i.Name,
                    Note = i.Note,
                })
                .ToList(),
            Steps = (recipe.Steps ?? [])
                .Where(s => s is not null)
                .Select(s => new StepDraft { Section = s.Section, Text = s.Text })
                .ToList(),
        };
    }

    private static string? Number(int? value) => value?.ToString(CultureInfo.InvariantCulture);
}
