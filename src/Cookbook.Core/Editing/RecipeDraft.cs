namespace Cookbook.Core.Editing;

/// <summary>
/// The editor's values exactly as typed (SPEC §6.4). Every field is raw text so a 422 re-render can show the
/// user's input unchanged; <see cref="RecipeValidator"/> turns it into <see cref="RecipeContent"/>.
/// </summary>
public sealed class RecipeDraft
{
    public string? Title { get; set; }

    public string? Description { get; set; }

    public string? Servings { get; set; }

    public string? PrepMinutes { get; set; }

    public string? CookMinutes { get; set; }

    public string? TotalMinutes { get; set; }

    /// <summary>Comma-separated (SPEC §4.3).</summary>
    public string? Tags { get; set; }

    public string? Notes { get; set; }

    public IList<IngredientDraft> Ingredients { get; set; } = [];

    public IList<StepDraft> Steps { get; set; } = [];
}

/// <summary>One editor ingredient row. <see cref="Key"/> identifies the row in field names and errors.</summary>
public sealed class IngredientDraft
{
    public string? Key { get; set; }

    public string? Group { get; set; }

    /// <summary>Quantity text (SPEC §4.2), e.g. <c>1 1/2</c> or <c>1-2</c>.</summary>
    public string? Quantity { get; set; }

    public string? Unit { get; set; }

    public string? Name { get; set; }

    public string? Note { get; set; }

    public bool IsBlank =>
        string.IsNullOrWhiteSpace(Group) && string.IsNullOrWhiteSpace(Quantity) && string.IsNullOrWhiteSpace(Unit)
        && string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(Note);
}

/// <summary>One editor step row.</summary>
public sealed class StepDraft
{
    public string? Key { get; set; }

    public string? Section { get; set; }

    public string? Text { get; set; }

    public bool IsBlank => string.IsNullOrWhiteSpace(Section) && string.IsNullOrWhiteSpace(Text);
}
