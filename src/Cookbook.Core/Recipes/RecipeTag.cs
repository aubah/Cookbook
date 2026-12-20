namespace Cookbook.Core.Recipes;

public sealed class RecipeTag
{
    public int RecipeId { get; set; }

    /// <summary>Normalized per SPEC §4.3.</summary>
    public required string Name { get; set; }
}
