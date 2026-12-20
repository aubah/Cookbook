using System.Text;
using System.Text.RegularExpressions;

namespace Cookbook.Core.Text;

/// <summary>Shared text folding: NFKC → lowercase (invariant) → whitespace runs collapsed → trimmed (SPEC §4.3–4.5).</summary>
internal static partial class TextKey
{
    public static string Fold(string text) =>
        CollapseWhitespace(text.Normalize(NormalizationForm.FormKC).ToLowerInvariant());

    public static string CollapseWhitespace(string text) => Whitespace().Replace(text, " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
