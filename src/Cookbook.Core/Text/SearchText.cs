namespace Cookbook.Core.Text;

/// <summary>SPEC §4.5: folded title, ingredient names and tags joined with newlines.</summary>
public static class SearchText
{
    public static string Build(string title, IEnumerable<string> ingredientNames, IEnumerable<string> tags)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(ingredientNames);
        ArgumentNullException.ThrowIfNull(tags);
        return string.Join('\n', new[] { title }.Concat(ingredientNames).Concat(tags).Select(TextKey.Fold));
    }
}
