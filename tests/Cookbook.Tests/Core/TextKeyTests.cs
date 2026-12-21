using Cookbook.Core.Text;

namespace Cookbook.Tests.Core;

public sealed class TextKeyTests
{
    [Fact]
    public void TagsAreNormalizedDistinctAndOrdered() =>
        TagNormalizer.Normalize(" Grill,  BBQ ,grill, Скара ").ShouldBe(["grill", "bbq", "скара"]);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" , ,, ")]
    public void BlankTagsGiveEmptyList(string? input) => TagNormalizer.Normalize(input).ShouldBeEmpty();

    [Fact]
    public void TagWhitespaceIsCollapsed() => TagNormalizer.Normalize("Main   Course").ShouldBe(["main course"]);

    [Fact]
    public void TitleKeyNormalizesCaseAndWhitespace() =>
        TitleKey.From("  Пиле  на СКАРА ").ShouldBe("пиле на скара");

    [Fact]
    public void TitleKeyAppliesNfkc() => TitleKey.From("ﬁsh") .ShouldBe("fish");

    [Fact]
    public void SearchTextJoinsTitleIngredientNamesAndTags() =>
        SearchText.Build("Пиле на СКАРА", ["Пилешки  бутчета", "Sea Salt"], ["скара"])
            .ShouldBe("пиле на скара\nпилешки бутчета\nsea salt\nскара");

    [Theory]
    [InlineData(0, "0 мин")]
    [InlineData(45, "45 мин")]
    [InlineData(60, "1 ч")]
    [InlineData(90, "1 ч 30 мин")]
    [InlineData(1500, "25 ч")]
    public void DurationsFormat(int minutes, string expected) => Durations.Format(minutes).ShouldBe(expected);
}
