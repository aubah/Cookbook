using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.8: security headers, CSP-safe views, request size cap.</summary>
public sealed partial class SecurityHardeningTests
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<bool, string> Pages => new()
    {
        { false, "/" },
        { false, "/paste" },
        { false, "/recipes/new" },
        { false, "/health" },
        { false, "/css/site.css" },
        { false, "/recipes/999" },
        { true, "/" }, // 302 challenge
        { true, "/login" },
        { true, "/health" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task EveryResponseCarriesSecurityHeaders(bool secured, string path)
    {
        await using var factory = new CookbookWebFactory(settings: secured ? TestOwner.Settings() : null);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        Header(response, "Content-Security-Policy").ShouldBe(Csp);
        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Referrer-Policy").ShouldBe("same-origin");
        Header(response, "Permissions-Policy").ShouldBe("camera=(), microphone=(), geolocation=()");
        response.Headers.Contains("Strict-Transport-Security").ShouldBeFalse();
    }

    [Fact]
    public async Task HstsOnlyOnHttps()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        using var response = await client.GetAsync(new Uri("/", UriKind.Relative), Ct);

        Header(response, "Strict-Transport-Security").ShouldBe("max-age=31536000");
    }

    [Fact]
    public async Task KestrelSendsNoServerHeaderAndCapsBodies()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var kestrel = factory.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        kestrel.AddServerHeader.ShouldBeFalse();
        kestrel.Limits.MaxRequestBodySize.ShouldBe(1_000_000);
    }

    [Fact]
    public async Task BodyOverOneMegabyteIs413()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();
        using var big = new ByteArrayContent(new byte[1_000_001]);
        big.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");
        using var small = new ByteArrayContent(new byte[10]);
        small.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");

        using var tooBig = await client.PostAsync(new Uri("/paste", UriKind.Relative), big, Ct);
        using var fine = await client.PostAsync(new Uri("/paste", UriKind.Relative), small, Ct);

        tooBig.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        fine.StatusCode.ShouldBe(HttpStatusCode.BadRequest); // reaches MVC: antiforgery rejects it
    }

    [Fact]
    public void ViewsHaveNoInlineScriptsStylesOrHxOn()
    {
        var views = Directory.GetFiles(Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web", "Views"), "*.cshtml", SearchOption.AllDirectories);
        views.ShouldNotBeEmpty();

        foreach (var view in views)
        {
            var text = File.ReadAllText(view);
            InlineScript().IsMatch(text).ShouldBeFalse(view);
            text.ShouldNotContain("style=", Case.Insensitive, view);
            text.ShouldNotContain("hx-on", Case.Insensitive, view);
            text.ShouldNotContain("<style", Case.Insensitive, view);
        }
    }

    [Fact]
    public async Task LayoutConfiguresHtmxForCsp()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient();

        var html = await client.GetStringAsync(new Uri("/recipes/new", UriKind.Relative), Ct);

        html.ShouldContain("""<meta name="htmx-config" content='{"includeIndicatorStyles":false,"allowEval":false}' />""");
        html.ShouldContain("<script src=\"/js/site.js");
        html.ShouldContain("class=\"remove-row\"");
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "<missing>";

    [GeneratedRegex("<script(?![^>]*\\bsrc=)[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex InlineScript();
}
