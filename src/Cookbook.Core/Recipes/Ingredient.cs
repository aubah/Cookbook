namespace Cookbook.Core.Recipes;

public sealed class Ingredient
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    /// <summary>0-based order within the recipe.</summary>
    public int Position { get; set; }

    public string? GroupName { get; set; }

    public decimal? Quantity { get; set; }

    /// <summary>Upper bound of a range ("1–2"); requires <see cref="Quantity"/> and is greater than it.</summary>
    public decimal? QuantityMax { get; set; }

    public string? Unit { get; set; }

    public required string Name { get; set; }

    public string? Note { get; set; }
}
