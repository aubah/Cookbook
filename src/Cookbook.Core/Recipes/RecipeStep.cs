namespace Cookbook.Core.Recipes;

public sealed class RecipeStep
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    /// <summary>0-based order within the recipe.</summary>
    public int Position { get; set; }

    /// <summary>Header shown before this step when it differs from the previous step's.</summary>
    public string? Section { get; set; }

    public required string Text { get; set; }
}
