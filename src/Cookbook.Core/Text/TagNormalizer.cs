namespace Cookbook.Core.Text;

/// <summary>SPEC §4.3: comma-separated input → folded, non-empty, distinct tags in first-seen order.</summary>
public static class TagNormalizer
{
    public static IReadOnlyList<string> Normalize(string? commaSeparated) =>
        string.IsNullOrWhiteSpace(commaSeparated) ? [] : Normalize(commaSeparated.Split(','));

    public static IReadOnlyList<string> Normalize(IEnumerable<string?> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        return tags
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => TextKey.Fold(t!))
            .Where(t => t.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
