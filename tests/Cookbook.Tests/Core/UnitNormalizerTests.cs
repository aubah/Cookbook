using Cookbook.Core.Text;

namespace Cookbook.Tests.Core;

public sealed class UnitNormalizerTests
{
    [Theory]
    [InlineData("g", "g")]
    [InlineData("grams", "g")]
    [InlineData("гр", "g")]
    [InlineData("г.", "g")]
    [InlineData("kg", "kg")]
    [InlineData("Kilograms", "kg")]
    [InlineData("кг", "kg")]
    [InlineData("ml", "ml")]
    [InlineData("millilitres", "ml")]
    [InlineData("мл", "ml")]
    [InlineData("l", "l")]
    [InlineData("liters", "l")]
    [InlineData("литра", "l")]
    [InlineData("tsp", "tsp")]
    [InlineData("teaspoon", "tsp")]
    [InlineData("ч.л.", "tsp")]
    [InlineData("ч. л.", "tsp")]
    [InlineData("чаени лъжички", "tsp")]
    [InlineData("tbsp", "tbsp")]
    [InlineData("Tablespoons", "tbsp")]
    [InlineData("с. л.", "tbsp")]
    [InlineData("с.л.", "tbsp")]
    [InlineData("супени   лъжици", "tbsp")]
    [InlineData("cup", "cup")]
    [InlineData("cups", "cup")]
    [InlineData("ч.ч.", "cup")]
    [InlineData("чаша", "cup")]
    [InlineData("pcs", "pcs")]
    [InlineData("pieces", "pcs")]
    [InlineData("бр.", "pcs")]
    [InlineData("броя", "pcs")]
    [InlineData("pinch", "pinch")]
    [InlineData("pinches", "pinch")]
    [InlineData("щипка", "pinch")]
    [InlineData("clove", "clove")]
    [InlineData("Cloves", "clove")]
    [InlineData("скилидки", "clove")]
    [InlineData("oz", "oz")]
    [InlineData("ounces", "oz")]
    [InlineData("lb", "lb")]
    [InlineData("lbs", "lb")]
    [InlineData("pounds", "lb")]
    [InlineData("  ГР  ", "g")]
    public void MapsSynonymsToCanonicalCodes(string input, string expected) =>
        UnitNormalizer.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData("handful", "handful")]
    [InlineData("  шепа ", "шепа")]
    [InlineData("bunch.", "bunch.")]
    public void KeepsUnknownUnitsAsGiven(string input, string expected) =>
        UnitNormalizer.Normalize(input).ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankIsNull(string? input) => UnitNormalizer.Normalize(input).ShouldBeNull();
}
