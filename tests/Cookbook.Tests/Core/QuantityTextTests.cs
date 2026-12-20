using Cookbook.Core.Text;

namespace Cookbook.Tests.Core;

public sealed class QuantityTextTests
{
    [Theory]
    [InlineData("2", "2", null)]
    [InlineData("0.5", "0.5", null)]
    [InlineData("0,5", "0.5", null)]
    [InlineData("1/2", "0.5", null)]
    [InlineData("1 1/2", "1.5", null)]
    [InlineData("½", "0.5", null)]
    [InlineData("1½", "1.5", null)]
    [InlineData("1 ½", "1.5", null)]
    [InlineData("¾", "0.75", null)]
    [InlineData("1-2", "1", "2")]
    [InlineData("1 – 2", "1", "2")]
    [InlineData("1—2", "1", "2")]
    [InlineData("1/2-1", "0.5", "1")]
    [InlineData("1/3", "0.333", null)]
    [InlineData("2/3", "0.667", null)]
    [InlineData(" 250 ", "250", null)]
    [InlineData("0", "0", null)]
    public void ParsesAcceptedForms(string input, string expectedMin, string? expectedMax)
    {
        QuantityText.TryParse(input, out var min, out var max).ShouldBeTrue();

        min.ShouldBe(decimal.Parse(expectedMin, System.Globalization.CultureInfo.InvariantCulture));
        max.ShouldBe(expectedMax is null ? null : decimal.Parse(expectedMax, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankIsEmpty(string? input)
    {
        QuantityText.TryParse(input, out var min, out var max).ShouldBeTrue();

        min.ShouldBeNull();
        max.ShouldBeNull();
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("1/0")]
    [InlineData("abc")]
    [InlineData("2-1")]
    [InlineData("1-1")]
    [InlineData("1-2-3")]
    [InlineData("2 cups")]
    [InlineData("1.2.3")]
    [InlineData("1-")]
    public void RejectsInvalidForms(string input) =>
        QuantityText.TryParse(input, out _, out _).ShouldBeFalse();

    [Theory]
    [InlineData("1.5", null, "1.5")]
    [InlineData("1", "2", "1–2")]
    [InlineData("0.333", null, "0.333")]
    [InlineData("250.000", null, "250")]
    public void Formats(string min, string? max, string expected) =>
        QuantityText.Format(
            decimal.Parse(min, System.Globalization.CultureInfo.InvariantCulture),
            max is null ? null : decimal.Parse(max, System.Globalization.CultureInfo.InvariantCulture))
            .ShouldBe(expected);

    [Fact]
    public void FormatsNullAsEmpty() => QuantityText.Format(null, null).ShouldBe(string.Empty);

    [Theory]
    [InlineData("1 1/2", "1.5")]
    [InlineData("1 – 2", "1–2")]
    [InlineData("½", "0.5")]
    public void FormatRoundTripsTheCanonicalForm(string input, string canonical)
    {
        QuantityText.TryParse(input, out var min, out var max).ShouldBeTrue();
        var formatted = QuantityText.Format(min, max);
        formatted.ShouldBe(canonical);

        QuantityText.TryParse(formatted, out var min2, out var max2).ShouldBeTrue();
        (min2, max2).ShouldBe((min, max));
    }
}
