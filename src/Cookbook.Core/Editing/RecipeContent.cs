using Cookbook.Core.Recipes;
using Cookbook.Core.Text;

namespace Cookbook.Core.Editing;

/// <summary>Validated, normalized recipe values (SPEC §3.3), ready to apply to a <see cref="Recipe"/>.</summary>
public sealed record RecipeContent(
    string Title,
    string? Description,
    int? Servings,
    int? PrepMinutes,
    int? CookMinutes,
    int? TotalMinutes,
    string? Notes,
    IReadOnlyList<string> Tags,
    IReadOnlyList<IngredientContent> Ingredients,
    IReadOnlyList<StepContent> Steps)
{
    /// <summary>Sets every editable field, replaces all children in order, and recomputes TitleKey and SearchText.</summary>
    public void ApplyTo(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        recipe.Title = Title;
        recipe.TitleKey = TitleKey.From(Title);
        recipe.Description = Description;
        recipe.Servings = Servings;
        recipe.PrepMinutes = PrepMinutes;
        recipe.CookMinutes = CookMinutes;
        recipe.TotalMinutes = TotalMinutes;
        recipe.Notes = Notes;
        recipe.SearchText = SearchText.Build(Title, Ingredients.Select(i => i.Name), Tags);

        recipe.Ingredients.Clear();
        foreach (var (row, position) in Ingredients.Select((row, i) => (row, i)))
        {
            recipe.Ingredients.Add(new Ingredient
            {
                Position = position,
                GroupName = row.Group,
                Quantity = row.Quantity,
                QuantityMax = row.QuantityMax,
                Unit = row.Unit,
                Name = row.Name,
                Note = row.Note,
            });
        }

        recipe.Steps.Clear();
        foreach (var (row, position) in Steps.Select((row, i) => (row, i)))
        {
            recipe.Steps.Add(new RecipeStep { Position = position, Section = row.Section, Text = row.Text });
        }

        recipe.Tags.Clear();
        foreach (var tag in Tags)
        {
            recipe.Tags.Add(new RecipeTag { Name = tag });
        }
    }
}

public sealed record IngredientContent(string? Group, decimal? Quantity, decimal? QuantityMax, string? Unit, string Name, string? Note);

public sealed record StepContent(string? Section, string Text);
