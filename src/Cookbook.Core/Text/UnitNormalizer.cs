namespace Cookbook.Core.Text;

/// <summary>Maps unit synonyms to canonical codes (SPEC §4.1). Unknown units are kept as given (trimmed).</summary>
public static class UnitNormalizer
{
    private static readonly Dictionary<string, string> Synonyms = Build(new Dictionary<string, string[]>
    {
        ["g"] = ["g", "gr", "gram", "grams", "gramme", "grammes", "г", "гр", "грам", "грама"],
        ["kg"] = ["kg", "kilo", "kilos", "kilogram", "kilograms", "кг", "килограм", "килограма"],
        ["ml"] = ["ml", "milliliter", "milliliters", "millilitre", "millilitres", "мл"],
        ["l"] = ["l", "liter", "liters", "litre", "litres", "л", "литър", "литра"],
        ["tsp"] = ["tsp", "teaspoon", "teaspoons", "ч.л", "ч. л", "чаена лъжичка", "чаени лъжички", "лъжичка", "лъжички"],
        ["tbsp"] = ["tbsp", "tbs", "tablespoon", "tablespoons", "с.л", "с. л", "супена лъжица", "супени лъжици", "лъжица", "лъжици"],
        ["cup"] = ["cup", "cups", "ч.ч", "ч. ч", "чаша", "чаши", "чаена чаша", "чаени чаши"],
        ["pcs"] = ["pc", "pcs", "piece", "pieces", "бр", "брой", "броя"],
        ["pinch"] = ["pinch", "pinches", "щипка", "щипки"],
        ["clove"] = ["clove", "cloves", "скилидка", "скилидки"],
        ["oz"] = ["oz", "ounce", "ounces", "унция", "унции"],
        ["lb"] = ["lb", "lbs", "pound", "pounds", "фунт", "фунта"],
    });

    /// <summary>Bulgarian display form of each canonical code (SPEC §4.1, §6.12). Each one normalizes back to its code.</summary>
    private static readonly Dictionary<string, string> DisplayForms = new(StringComparer.Ordinal)
    {
        ["g"] = "г",
        ["kg"] = "кг",
        ["ml"] = "мл",
        ["l"] = "л",
        ["tsp"] = "ч.л.",
        ["tbsp"] = "с.л.",
        ["cup"] = "ч.ч.",
        ["pcs"] = "бр.",
        ["pinch"] = "щипка",
        ["clove"] = "скилидка",
        ["oz"] = "унция",
        ["lb"] = "фунт",
    };

    /// <summary>A canonical code → its Bulgarian form; any other unit (and null) is returned unchanged.</summary>
    public static string? Display(string? unit) =>
        unit is not null && DisplayForms.TryGetValue(unit, out var display) ? display : unit;

    public static string? Normalize(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return null;
        }

        var lookup = TextKey.CollapseWhitespace(unit).TrimEnd('.');
        return Synonyms.TryGetValue(lookup, out var canonical) ? canonical : unit.Trim();
    }

    private static Dictionary<string, string> Build(Dictionary<string, string[]> table)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (canonical, synonyms) in table)
        {
            foreach (var synonym in synonyms)
            {
                map.Add(synonym, canonical);
            }
        }

        return map;
    }
}
