using System.Globalization;

namespace Cookbook.Core.Text;

public static class Durations
{
    /// <summary><c>90</c> → <c>1 h 30 min</c>; a zero part is omitted, and 0 is <c>0 min</c> (SPEC §6.7).</summary>
    public static string Format(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var hours = minutes / 60;
        var rest = minutes % 60;
        return (hours, rest) switch
        {
            (0, _) => string.Create(CultureInfo.InvariantCulture, $"{rest} min"),
            (_, 0) => string.Create(CultureInfo.InvariantCulture, $"{hours} h"),
            _ => string.Create(CultureInfo.InvariantCulture, $"{hours} h {rest} min"),
        };
    }
}
