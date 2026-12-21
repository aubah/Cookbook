using System.Globalization;

namespace Cookbook.Core.Text;

public static class Durations
{
    /// <summary><c>90</c> → <c>1 ч 30 мин</c>; a zero part is omitted, and 0 is <c>0 мин</c> (SPEC §6.7, §6.12).</summary>
    public static string Format(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var hours = minutes / 60;
        var rest = minutes % 60;
        return (hours, rest) switch
        {
            (0, _) => string.Create(CultureInfo.InvariantCulture, $"{rest} мин"),
            (_, 0) => string.Create(CultureInfo.InvariantCulture, $"{hours} ч"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{hours} ч {rest} мин"),
        };
    }
}
