using System.Globalization;
using System.Text.RegularExpressions;

namespace Cookbook.Core.Text;

/// <summary>Parses and formats ingredient quantities and ranges (SPEC §4.2).</summary>
public static partial class QuantityText
{
    private static readonly char[] RangeSeparators = ['-', '–', '—'];

    private static readonly Dictionary<char, decimal> VulgarFractions = new()
    {
        ['½'] = 0.5m,
        ['⅓'] = 1m / 3m,
        ['⅔'] = 2m / 3m,
        ['¼'] = 0.25m,
        ['¾'] = 0.75m,
        ['⅛'] = 0.125m,
    };

    /// <summary>
    /// Blank → (null, null). Otherwise one amount or a range <c>a-b</c> (any of <c>- – —</c>) with <c>b &gt; a</c>.
    /// Values are rounded to 3 decimals. Returns false for anything else (negative, zero denominator, text, ...).
    /// </summary>
    public static bool TryParse(string? text, out decimal? min, out decimal? max)
    {
        min = null;
        max = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var parts = text.Split(RangeSeparators);
        switch (parts.Length)
        {
            case 1 when TryParseAmount(parts[0], out var single):
                min = single;
                return true;
            case 2 when TryParseAmount(parts[0], out var low) && TryParseAmount(parts[1], out var high) && high > low:
                min = low;
                max = high;
                return true;
            default:
                return false;
        }
    }

    /// <summary>Invariant <c>0.###</c>; a range is <c>min–max</c> (en dash); (null, _) → empty.</summary>
    public static string Format(decimal? min, decimal? max)
    {
        if (min is null)
        {
            return string.Empty;
        }

        var low = min.Value.ToString("0.###", CultureInfo.InvariantCulture);
        return max is null ? low : $"{low}–{max.Value.ToString("0.###", CultureInfo.InvariantCulture)}";
    }

    private static bool TryParseAmount(string text, out decimal value)
    {
        value = 0;
        var s = text.Trim();
        if (s.Length == 0)
        {
            return false;
        }

        if (VulgarFractions.TryGetValue(s[^1], out var fraction))
        {
            var whole = s[..^1].Trim();
            if (whole.Length == 0)
            {
                value = Round(fraction);
                return true;
            }

            if (!Integer().IsMatch(whole))
            {
                return false;
            }

            value = Round(decimal.Parse(whole, CultureInfo.InvariantCulture) + fraction);
            return true;
        }

        if (Mixed().Match(s) is { Success: true } mixed)
        {
            return TryDivide(mixed.Groups["n"].Value, mixed.Groups["d"].Value, out var part)
                && Assign(decimal.Parse(mixed.Groups["w"].Value, CultureInfo.InvariantCulture) + part, out value);
        }

        if (Fraction().Match(s) is { Success: true } frac)
        {
            return TryDivide(frac.Groups["n"].Value, frac.Groups["d"].Value, out var part) && Assign(part, out value);
        }

        if (Decimal().IsMatch(s))
        {
            return Assign(decimal.Parse(s.Replace(',', '.'), CultureInfo.InvariantCulture), out value);
        }

        return false;
    }

    private static bool TryDivide(string numerator, string denominator, out decimal value)
    {
        value = 0;
        var d = decimal.Parse(denominator, CultureInfo.InvariantCulture);
        if (d == 0)
        {
            return false;
        }

        value = decimal.Parse(numerator, CultureInfo.InvariantCulture) / d;
        return true;
    }

    private static bool Assign(decimal raw, out decimal value)
    {
        value = Round(raw);
        return true;
    }

    private static decimal Round(decimal value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);

    [GeneratedRegex(@"^[0-9]{1,6}$")]
    private static partial Regex Integer();

    [GeneratedRegex(@"^[0-9]{1,6}([.,][0-9]{1,6})?$")]
    private static partial Regex Decimal();

    [GeneratedRegex(@"^(?<n>[0-9]{1,6})\s*/\s*(?<d>[0-9]{1,6})$")]
    private static partial Regex Fraction();

    [GeneratedRegex(@"^(?<w>[0-9]{1,6})\s+(?<n>[0-9]{1,6})\s*/\s*(?<d>[0-9]{1,6})$")]
    private static partial Regex Mixed();
}
