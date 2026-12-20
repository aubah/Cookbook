using System.Net;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §2.1, §6.6: vendored Bootstrap CSS, no Bootstrap JS, dark mode from the system setting.</summary>
public sealed class StylingTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LayoutUsesVendoredBootstrapCssOnly()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/", UriKind.Relative), Ct);
        using var css = await client.GetAsync(new Uri("/lib/bootstrap/bootstrap.min.css", UriKind.Relative), Ct);

        html.ShouldContain("<link rel=\"stylesheet\" href=\"/lib/bootstrap/bootstrap.min.css");
        html.ShouldNotContain("pico", Case.Insensitive);
        html.ShouldNotContain("bootstrap.bundle", Case.Insensitive);
        html.ShouldNotContain("bootstrap.min.js", Case.Insensitive);
        css.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await css.Content.ReadAsStringAsync(Ct)).ShouldStartWith("@charset \"UTF-8\";/*!\n * Bootstrap  v5.3");
    }

    [Fact]
    public void PicoIsRemoved() =>
        Directory.Exists(Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web", "wwwroot", "lib", "pico")).ShouldBeFalse();

    [Fact]
    public void SiteJsFollowsTheSystemColorScheme()
    {
        var js = File.ReadAllText(Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web", "wwwroot", "js", "site.js"));

        js.ShouldContain("prefers-color-scheme: dark");
        js.ShouldContain("data-bs-theme");
        js.ShouldContain("addEventListener(\"change\"");
        js.ShouldContain(".editor-row");
    }
}
