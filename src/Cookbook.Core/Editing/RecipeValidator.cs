using System.Globalization;
using Cookbook.Core.Text;

namespace Cookbook.Core.Editing;

/// <summary>
/// Outcome of validating a <see cref="RecipeDraft"/>. <see cref="Errors"/> maps editor field names
/// (<c>Title</c>, <c>Ingredients[key].Name</c>, ...) to messages; <see cref="Content"/> is set only when there are none.
/// </summary>
public sealed record RecipeValidation(IReadOnlyDictionary<string, string> Errors, RecipeContent? Content)
{
    public bool IsValid => Content is not null;
}

/// <summary>SPEC §3.3: blank rows dropped, every limit of §3.2 enforced, nothing truncated.</summary>
public static class RecipeValidator
{
    public const int MaxTitle = 200;
    public const int MaxDescription = 2000;
    public const int MaxNotes = 4000;
    public const int MaxServings = 1000;
    public const int MaxMinutes = 10080;
    public const int MaxTags = 20;
    public const int MaxTag = 40;
    public const int MaxGroup = 100;
    public const int MaxUnit = 30;
    public const int MaxIngredientName = 200;
    public const int MaxIngredientNote = 200;
    public const int MaxSection = 100;
    public const int MaxStepText = 2000;

    public static RecipeValidation Validate(RecipeDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        var title = Clean(draft.Title);
        if (title is null)
        {
            errors["Title"] = "Заглавието е задължително.";
        }
        else
        {
            CheckLength(title, "Title", "Заглавие", MaxTitle, errors);
        }

        var description = Text(draft.Description, "Description", "Описание", MaxDescription, errors);
        var notes = Text(draft.Notes, "Notes", "Бележки", MaxNotes, errors);
        var servings = Number(draft.Servings, "Servings", "Порции", 1, MaxServings, errors);
        var prep = Number(draft.PrepMinutes, "PrepMinutes", "Подготовка (мин)", 0, MaxMinutes, errors);
        var cook = Number(draft.CookMinutes, "CookMinutes", "Готвене (мин)", 0, MaxMinutes, errors);
        var total = Number(draft.TotalMinutes, "TotalMinutes", "Общо (мин)", 0, MaxMinutes, errors);

        var tags = TagNormalizer.Normalize(draft.Tags);
        if (tags.Count > MaxTags)
        {
            errors["Tags"] = $"Най-много {MaxTags} етикета.";
        }
        else if (tags.Any(t => t.Length > MaxTag))
        {
            errors["Tags"] = $"Всеки етикет трябва да е най-много {MaxTag} знака.";
        }

        var ingredients = new List<IngredientContent>();
        foreach (var row in draft.Ingredients.Where(r => !r.IsBlank))
        {
            var p = $"Ingredients[{row.Key}]";
            var name = Clean(row.Name);
            if (name is null)
            {
                errors[$"{p}.Name"] = "Името е задължително.";
            }
            else
            {
                CheckLength(name, $"{p}.Name", "Име", MaxIngredientName, errors);
            }

            if (!QuantityText.TryParse(row.Quantity, out var quantity, out var quantityMax))
            {
                errors[$"{p}.Quantity"] = "Количеството трябва да е число, дроб или диапазон (напр. 2, 1/2, 1-2).";
            }

            var unit = UnitNormalizer.Normalize(row.Unit);
            if (unit is not null)
            {
                CheckLength(unit, $"{p}.Unit", "Мярка", MaxUnit, errors);
            }

            var group = Text(row.Group, $"{p}.Group", "Група", MaxGroup, errors);
            var note = Text(row.Note, $"{p}.Note", "Бележка", MaxIngredientNote, errors);
            ingredients.Add(new IngredientContent(group, quantity, quantityMax, unit, name ?? string.Empty, note));
        }

        if (ingredients.Count == 0)
        {
            errors["Ingredients"] = "Добавете поне една съставка.";
        }

        var steps = new List<StepContent>();
        foreach (var row in draft.Steps.Where(r => !r.IsBlank))
        {
            var p = $"Steps[{row.Key}]";
            var text = Clean(row.Text);
            if (text is null)
            {
                errors[$"{p}.Text"] = "Текстът на стъпката е задължителен.";
            }
            else
            {
                CheckLength(text, $"{p}.Text", "Текст на стъпката", MaxStepText, errors);
            }

            var section = Text(row.Section, $"{p}.Section", "Раздел", MaxSection, errors);
            steps.Add(new StepContent(section, text ?? string.Empty));
        }

        if (steps.Count == 0)
        {
            errors["Steps"] = "Добавете поне една стъпка.";
        }

        return errors.Count > 0
            ? new RecipeValidation(errors, null)
            : new RecipeValidation(
                errors,
                new RecipeContent(title!, description, servings, prep, cook, total, notes, tags, ingredients, steps));
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Text(string? value, string field, string label, int max, Dictionary<string, string> errors)
    {
        var text = Clean(value);
        if (text is not null)
        {
            CheckLength(text, field, label, max, errors);
        }

        return text;
    }

    private static void CheckLength(string text, string field, string label, int max, Dictionary<string, string> errors)
    {
        if (text.Length > max)
        {
            errors[field] = $"Полето „{label}“ трябва да е най-много {max} знака.";
        }
    }

    private static int? Number(string? value, string field, string label, int min, int max, Dictionary<string, string> errors)
    {
        var text = Clean(value);
        if (text is null)
        {
            return null;
        }

        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= min && number <= max)
        {
            return number;
        }

        errors[field] = $"Полето „{label}“ трябва да е цяло число от {min} до {max}.";
        return null;
    }
}
