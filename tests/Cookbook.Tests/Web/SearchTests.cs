using System.Net;
using System.Text.RegularExpressions;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed partial class SearchTests
{
    private static async Task<CookbookWebFactory> SeededAsync()
    {
        var factory = new CookbookWebFactory();
        await factory.ShowTagsAsync(); // SPEC §6.10: these tests cover the tags-visible behaviour
        await factory.SeedAsync(
            TestRecipes.With("пиле на скара", ["пилешки бутчета", "Olive Oil"], "скара, chicken", TestRecipes.T0),
            TestRecipes.With("Beef Kebab", ["beef", "onion"], "скара, bbq", TestRecipes.T0.AddMinutes(1)),
            TestRecipes.With("Shopska Salad", ["tomato", "cucumber"], "salad", TestRecipes.T0.AddMinutes(2)),
            TestRecipes.With("100% beef burger", ["beef"], "", TestRecipes.T0.AddMinutes(3)),
            TestRecipes.With("100 beef bites", ["beef"], "", TestRecipes.T0.AddMinutes(4)),
            TestRecipes.With("a_b soup", ["water"], "", TestRecipes.T0.AddMinutes(5)),
            TestRecipes.With("axb soup", ["water"], "", TestRecipes.T0.AddMinutes(6)));
        return factory;
    }

    private static async Task<List<string>> TitlesAsync(HttpClient client, string query)
    {
        var html = await client.GetStringAsync(new Uri(query, UriKind.Relative), TestContext.Current.CancellationToken);
        return RecipeLink().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();
    }

    [Theory]
    [InlineData("скара", new[] { "Beef Kebab", "пиле на скара" })] // title + tag
    [InlineData("ПИЛЕ", new[] { "пиле на скара" })] // Cyrillic, case-insensitive, title + ingredient
    [InlineData("бутчета", new[] { "пиле на скара" })] // ingredient only
    [InlineData("OLIVE oil", new[] { "пиле на скара" })] // Latin, case-insensitive ingredient
    [InlineData("chicken", new[] { "пиле на скара" })] // tag only
    [InlineData("  kebab ", new[] { "Beef Kebab" })] // trimmed
    [InlineData("juicy", new string[0])] // description is not searched
    [InlineData("grill 20", new string[0])] // step text is not searched
    public async Task QueryMatchesTitleIngredientsAndTagsOnly(string q, string[] expected)
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        (await TitlesAsync(client, $"/?q={Uri.EscapeDataString(q)}")).Order(StringComparer.Ordinal)
            .ShouldBe(expected.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("100%", "100% beef burger")]
    [InlineData("a_b", "a_b soup")]
    public async Task LikeWildcardsAreMatchedLiterally(string q, string expected)
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        (await TitlesAsync(client, $"/?q={Uri.EscapeDataString(q)}")).ShouldBe([expected]);
    }

    [Fact]
    public async Task BackslashInQueryIsLiteral()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        (await TitlesAsync(client, $"/?q={Uri.EscapeDataString("\\")}")).ShouldBeEmpty();
    }

    [Fact]
    public async Task TagFilterAndCombinationWithQuery()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        (await TitlesAsync(client, $"/?tag={Uri.EscapeDataString("скара")}")).ShouldBe(["Beef Kebab", "пиле на скара"]);
        (await TitlesAsync(client, $"/?tag={Uri.EscapeDataString("Скара")}")).ShouldBe(["Beef Kebab", "пиле на скара"]);
        (await TitlesAsync(client, $"/?tag={Uri.EscapeDataString("скара")}&q=beef")).ShouldBe(["Beef Kebab"]);
        (await TitlesAsync(client, "/?tag=salad&q=beef")).ShouldBeEmpty();
    }

    [Fact]
    public async Task TagChipsListEveryTagWithCountsSortedByName()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative), TestContext.Current.CancellationToken);

        var chips = TagChip().Matches(html).Select(m => (WebUtility.HtmlDecode(m.Groups[1].Value), int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture))).ToList();
        chips.ShouldBe([("bbq", 1), ("chicken", 1), ("salad", 1), ("скара", 2)]);
        html.ShouldContain($"href=\"/?tag={Uri.EscapeDataString("скара")}\"");
    }

    [Fact]
    public async Task TagChipsKeepTheActiveQuery()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/?q=beef", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain($"href=\"/?tag={Uri.EscapeDataString("скара")}&amp;q=beef\"");
    }

    [Fact]
    public async Task HtmxRequestReturnsThePartialAndNormalRequestTheFullPage()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/?q=beef", UriKind.Relative));
        request.Headers.Add("HX-Request", "true");

        using var partial = await client.SendAsync(request, TestContext.Current.CancellationToken);
        var partialHtml = await partial.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var full = await client.GetStringAsync(new Uri("/?q=beef", UriKind.Relative), TestContext.Current.CancellationToken);

        partial.StatusCode.ShouldBe(HttpStatusCode.OK);
        partialHtml.ShouldNotContain("<html");
        partialHtml.ShouldContain("Beef Kebab");
        partialHtml.ShouldNotContain("Shopska Salad");
        full.ShouldContain("<html");
        full.ShouldContain("hx-get=\"/\"");
        full.ShouldContain("name=\"q\" value=\"beef\"");
    }

    [Fact]
    public async Task HistoryRestoreRequestGetsTheFullPage()
    {
        await using var factory = await SeededAsync();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/?q=beef", UriKind.Relative));
        request.Headers.Add("HX-Request", "true");
        request.Headers.Add("HX-History-Restore-Request", "true");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("<html");
    }

    [Fact]
    public async Task EmptyStates()
    {
        await using var seeded = await SeededAsync();
        using var client = seeded.CreateClient();
        var noMatch = await client.GetStringAsync(new Uri("/?q=zzz", UriKind.Relative), TestContext.Current.CancellationToken);
        noMatch.ShouldContain("Няма съвпадащи рецепти.");
        noMatch.ShouldNotContain("Все още няма рецепти.");

        await using var empty = new CookbookWebFactory();
        using var emptyClient = empty.CreateClient();
        var none = await emptyClient.GetStringAsync(new Uri("/?q=zzz", UriKind.Relative), TestContext.Current.CancellationToken);
        none.ShouldContain("Все още няма рецепти. Поставете една.");
        none.ShouldNotContain("Няма съвпадащи рецепти.");
    }

    [GeneratedRegex("""<a href="/recipes/\d+">([^<]*)</a>""")]
    private static partial Regex RecipeLink();

    [GeneratedRegex("""<a class="tag-chip" href="[^"]*">([^<]*) \((\d+)\)</a>""")]
    private static partial Regex TagChip();
}
