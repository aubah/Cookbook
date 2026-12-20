namespace Cookbook.Core.Parsing;

/// <summary>
/// An AI-extracted recipe. <b>Untrusted</b>: any field may be missing or out of range (and lists may be null when
/// it was deserialized from a form). It only prefills the editor (SPEC §5.1, §6.4); it is never saved directly.
/// </summary>
public sealed record ParsedRecipe(
    string? Title,
    string? Description,
    int? Servings,
    int? PrepMinutes,
    int? CookMinutes,
    int? TotalMinutes,
    IReadOnlyList<ParsedIngredient> Ingredients,
    IReadOnlyList<ParsedStep> Steps,
    IReadOnlyList<string> Tags,
    string? Notes);

public sealed record ParsedIngredient(string? Group, decimal? Quantity, decimal? QuantityMax, string? Unit, string? Name, string? Note);

public sealed record ParsedStep(string? Section, string? Text);
