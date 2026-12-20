using System.Net;
using System.Text.RegularExpressions;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

public sealed partial class EditorRowTests
{
    [Theory]
    [InlineData("/editor/ingredient-row", "Ingredients", "Name")]
    [InlineData("/editor/step-row", "Steps", "Text")]
    public async Task ReturnsOneRowPartialWithFreshKey(string path, string list, string field)
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var first = await GetAsync(client, path);
        var second = await GetAsync(client, path);

        first.ShouldNotContain("<html");
        CreateRecipeTests.CountOf(first, $"name=\"{list}.Index\"").ShouldBe(1);
        var key1 = KeyOf(first, list);
        var key2 = KeyOf(second, list);
        key1.ShouldNotBe(key2);
        first.ShouldContain($"name=\"{list}[{key1}].{field}\"");
    }

    private static async Task<string> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static string KeyOf(string html, string list)
    {
        var key = Regex.Match(html, $"name=\"{list}.Index\" value=\"([^\"]+)\"").Groups[1].Value;
        key.ShouldNotBeNullOrEmpty();
        return key;
    }
}
