using Cookbook.Core.Text;

namespace Cookbook.Tests.Core;

/// <summary>SPEC §4.1 display forms for the Bulgarian UI (§6.12).</summary>
public sealed class UnitDisplayTests
{
    [Theory]
    [InlineData("g", "г")]
    [InlineData("kg", "кг")]
    [InlineData("ml", "мл")]
    [InlineData("l", "л")]
    [InlineData("tsp", "ч.л.")]
    [InlineData("tbsp", "с.л.")]
    [InlineData("cup", "ч.ч.")]
    [InlineData("pcs", "бр.")]
    [InlineData("pinch", "щипка")]
    [InlineData("clove", "скилидка")]
    [InlineData("oz", "унция")]
    [InlineData("lb", "фунт")]
    public void EveryCodeHasABulgarianFormThatNormalizesBack(string code, string display)
    {
        UnitNormalizer.Display(code).ShouldBe(display);
        UnitNormalizer.Normalize(UnitNormalizer.Display(code)).ShouldBe(code);
    }

    [Theory]
    [InlineData("handful")]
    [InlineData("връзка")]
    [InlineData("TBSP")] // stored units are always canonical lower-case codes; anything else is shown as stored
    public void UnknownUnitsAreShownAsStored(string unit) => UnitNormalizer.Display(unit).ShouldBe(unit);

    [Fact]
    public void NullStaysNull() => UnitNormalizer.Display(null).ShouldBeNull();

    [Theory]
    [InlineData("унция", "oz")]
    [InlineData("унции", "oz")]
    [InlineData("фунт", "lb")]
    [InlineData("фунта", "lb")]
    public void BulgarianOunceAndPoundAreSynonyms(string input, string code) => UnitNormalizer.Normalize(input).ShouldBe(code);
}
