using Cookbook.Core.Editing;
using Cookbook.Infrastructure.Recipes;

namespace Cookbook.Web.Models;

/// <summary>
/// The recipe editor (SPEC §6.4): the draft as typed, field errors, where the form posts, and the original paste
/// (read-only panel, plus a hidden field on create only: an update keeps the stored text) when the recipe came from one,
/// and the existing recipe a duplicate warning links to.
/// </summary>
public sealed record EditorViewModel(
    RecipeDraft Draft,
    IReadOnlyDictionary<string, string> Errors,
    string Action,
    string Heading,
    string? SourceText = null,
    bool PostsSourceText = true,
    DuplicateTitle? Duplicate = null)
{
    public string? Error(string field) => Errors.GetValueOrDefault(field);
}

/// <summary>One editor row plus the form's errors (keys like <c>Ingredients[key].Name</c>).</summary>
public sealed record RowModel<T>(T Row, IReadOnlyDictionary<string, string> Errors)
{
    public string? Error(string field) => Errors.GetValueOrDefault(field);
}

internal static class RowKeys
{
    public static string New() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Gives every row a key (rows posted without one, or new drafts) so field names and errors line up.</summary>
    public static RecipeDraft EnsureKeys(RecipeDraft draft)
    {
        foreach (var row in draft.Ingredients.Where(r => string.IsNullOrWhiteSpace(r.Key)))
        {
            row.Key = New();
        }

        foreach (var row in draft.Steps.Where(r => string.IsNullOrWhiteSpace(r.Key)))
        {
            row.Key = New();
        }

        return draft;
    }

    /// <summary>A new recipe: one empty ingredient row and one empty step row.</summary>
    public static RecipeDraft EmptyDraft() =>
        EnsureKeys(new RecipeDraft { Ingredients = [new IngredientDraft()], Steps = [new StepDraft()] });
}
