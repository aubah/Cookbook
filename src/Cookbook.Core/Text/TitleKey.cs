namespace Cookbook.Core.Text;

/// <summary>SPEC §4.4: the duplicate-warning key.</summary>
public static class TitleKey
{
    public static string From(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TextKey.Fold(text);
    }
}
