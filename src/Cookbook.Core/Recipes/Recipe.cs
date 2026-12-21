namespace Cookbook.Core.Recipes;

/// <summary>A stored recipe (SPEC §3.2). Children are owned and replaced as a whole on save (SPEC §3.1).</summary>
public sealed class Recipe
{
    public int Id { get; set; }

    public required string Title { get; set; }

    /// <summary>SPEC §4.4; drives the duplicate warning.</summary>
    public string TitleKey { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int? Servings { get; set; }

    public int? PrepMinutes { get; set; }

    public int? CookMinutes { get; set; }

    public int? TotalMinutes { get; set; }

    public string? Notes { get; set; }

    /// <summary>The original paste, verbatim. NULL for manual entries.</summary>
    public string? SourceText { get; set; }

    /// <summary>SPEC §4.5; recomputed on every save.</summary>
    public string SearchText { get; set; } = string.Empty;

    /// <summary>SPEC §6.11: the public share link's token; null until first shared, then never changed.</summary>
    public string? ShareToken { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public ICollection<Ingredient> Ingredients { get; } = [];

    public ICollection<RecipeStep> Steps { get; } = [];

    public ICollection<RecipeTag> Tags { get; } = [];
}
