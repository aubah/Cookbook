using System.Net;
using System.Text.RegularExpressions;
using Cookbook.Core.Editing;
using Cookbook.Tests.Core;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.11: one permanent, public, read-only share link per recipe.</summary>
public sealed partial class ShareTests
{
    private const string Csp =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; form-action 'self'; frame-ancestors 'none'; base-uri 'self'; object-src 'none'";

    private static readonly WebApplicationFactoryClientOptions NoRedirects = new() { AllowAutoRedirect = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), Ct);

    private static Task<HttpResponseMessage> ShareAsync(HttpClient client, int id, bool antiforgery = true) =>
        Forms.PostAsync(client, $"/recipes/{id}/share", [], antiforgery);

    private static async Task<string> ShareAndGetTokenAsync(HttpClient client, int id)
    {
        using var response = await ShareAsync(client, id);
        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        var details = await client.GetStringAsync(new Uri($"/recipes/{id}", UriKind.Relative), Ct);
        return ShareLink().Match(details) is { Success: true } m
            ? m.Groups[1].Value
            : throw new InvalidOperationException("share link not found on the details page");
    }

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(",", values) : "<missing>";

    [Fact]
    public async Task NewRecipeIsNotSharedAndOffersShare()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);

        var html = await client.GetStringAsync(new Uri($"/recipes/{recipe.Id}", UriKind.Relative), Ct);

        (await factory.QueryAsync(db => db.Recipes.SingleAsync(Ct))).ShareToken.ShouldBeNull();
        html.ShouldContain($"action=\"/recipes/{recipe.Id}/share\"");
        html.ShouldContain("Всеки с връзката може да види рецептата. Връзката не може да бъде отменена.");
        html.ShouldNotContain("/s/");
    }

    [Fact]
    public async Task SharingRedirectsShowsTheLinkAndIsIdempotent()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);

        using var response = await ShareAsync(client, recipe.Id);
        var first = (await factory.QueryAsync(db => db.Recipes.SingleAsync(Ct))).ShareToken;
        var token = await ShareAndGetTokenAsync(client, recipe.Id); // second POST
        var details = await client.GetStringAsync(new Uri($"/recipes/{recipe.Id}", UriKind.Relative), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe($"/recipes/{recipe.Id}");
        first.ShouldNotBeNull();
        token.ShouldBe(first);
        details.ShouldContain($"href=\"/s/{token}\"");
        details.ShouldNotContain($"action=\"/recipes/{recipe.Id}/share\"");
    }

    [Fact]
    public async Task ShareRequiresAntiforgeryAndAKnownRecipe()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);

        using var noToken = await ShareAsync(client, recipe.Id, antiforgery: false);
        using var unknown = await ShareAsync(client, 999);

        noToken.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await factory.QueryAsync(db => db.Recipes.SingleAsync(Ct))).ShareToken.ShouldBeNull();
    }

    [Fact]
    public async Task TokensAreRandomBase64UrlAndDifferPerRecipe()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var first = TestRecipes.Valid("Banitsa");
        var second = TestRecipes.Valid("Tarator");
        await factory.SeedAsync(first, second);

        var a = await ShareAndGetTokenAsync(client, first.Id);
        var b = await ShareAndGetTokenAsync(client, second.Id);

        a.ShouldMatch("^[A-Za-z0-9_-]{22}$");
        b.ShouldMatch("^[A-Za-z0-9_-]{22}$");
        a.ShouldNotBe(b);
    }

    [Fact]
    public async Task EditingKeepsTheTokenAndThePublicPageShowsTheEdit()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);
        var token = await ShareAndGetTokenAsync(client, recipe.Id);

        var draft = RecipeValidatorTests.ValidDraft();
        draft.Title = "Banitsa with spinach";
        using var update = await Forms.PostAsync(client, $"/recipes/{recipe.Id}", Forms.RecipeFields(draft));
        var publicHtml = await client.GetStringAsync(new Uri($"/s/{token}", UriKind.Relative), Ct);

        update.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await factory.QueryAsync(db => db.Recipes.SingleAsync(Ct))).ShareToken.ShouldBe(token);
        publicHtml.ShouldContain("<h1>Banitsa with spinach</h1>");
    }

    [Fact]
    public async Task PublicPageIsAnonymousWhileShareRequiresSignIn()
    {
        await using var factory = new CookbookWebFactory(settings: TestOwner.Settings());
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);
        const string token = "AAAAAAAAAAAAAAAAAAAAAA";
        await factory.QueryAsync(db => db.Recipes.ExecuteUpdateAsync(s => s.SetProperty(r => r.ShareToken, token), Ct));
        using var client = factory.CreateClient(NoRedirects);

        using var publicPage = await GetAsync(client, $"/s/{token}");
        using var share = await Forms.PostAsync(client, $"/recipes/{recipe.Id}/share", [], antiforgery: false);

        publicPage.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await publicPage.Content.ReadAsStringAsync(Ct)).ShouldContain("<h1>Banitsa</h1>");
        share.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        share.Headers.Location!.AbsolutePath.ShouldBe("/login");
    }

    [Fact]
    public async Task PublicPageShowsOnlyTheRecipe()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = DetailsTests.SampleRecipe();
        await factory.SeedAsync(recipe);
        var token = await ShareAndGetTokenAsync(client, recipe.Id);

        using var response = await GetAsync(client, $"/s/{token}");
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<h1>Пиле на скара</h1>");
        html.ShouldContain("Juicy grilled chicken.");
        html.ShouldContain("Порции: 4");
        html.ShouldContain("1–2 скилидка garlic (crushed)");
        html.ShouldContain("<h3>Marinade</h3>");
        html.ShouldContain("Grill until done.");
        html.ShouldContain("<ol start=\"3\">");
        html.ShouldContain("Rest 5 minutes.");
        html.ShouldContain("<meta name=\"robots\" content=\"noindex, nofollow\"");
        html.ShouldNotContain("Sure! Here is a recipe...");
        html.ShouldNotContain("2026-07-01");
        html.ShouldNotContain("Created");
        html.ShouldNotContain("/edit");
        html.ShouldNotContain("/delete");
        html.ShouldNotContain("/share");
        html.ShouldNotContain("href=\"/paste\"");
        html.ShouldNotContain("href=\"/settings\"");
        html.ShouldNotContain("href=\"/\"");
        html.ShouldNotContain("Изход");
        html.ShouldNotContain("<form", Case.Insensitive);
        html.ShouldNotContain("__RequestVerificationToken");
        html.ShouldNotContain("antiforgery-token");
        html.ShouldNotContain("tag-chip"); // tags are hidden by default (§6.10)
    }

    [Fact]
    public async Task PublicPageShowsTagsAsPlainTextOnlyWhenTagsAreShown()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = DetailsTests.SampleRecipe();
        await factory.SeedAsync(recipe);
        await factory.ShowTagsAsync();
        var token = await ShareAndGetTokenAsync(client, recipe.Id);

        var html = await client.GetStringAsync(new Uri($"/s/{token}", UriKind.Relative), Ct);

        html.ShouldContain("<span class=\"tag-chip\">скара</span>");
        html.ShouldContain("<span class=\"tag-chip\">chicken</span>");
        html.ShouldNotContain("?tag=");
    }

    [Fact]
    public async Task PublicResponseCarriesNoIndexAndSecurityHeaders()
    {
        await using var factory = new CookbookWebFactory(settings: TestOwner.Settings());
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);
        const string token = "AAAAAAAAAAAAAAAAAAAAAA";
        await factory.QueryAsync(db => db.Recipes.ExecuteUpdateAsync(s => s.SetProperty(r => r.ShareToken, token), Ct));
        using var client = factory.CreateClient(NoRedirects);

        using var response = await GetAsync(client, $"/s/{token}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        Header(response, "X-Robots-Tag").ShouldBe("noindex, nofollow");
        Header(response, "Content-Security-Policy").ShouldBe(Csp);
        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Referrer-Policy").ShouldBe("same-origin");
        Header(response, "Permissions-Policy").ShouldBe("camera=(), microphone=(), geolocation=()");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownMalformedAndWrongCaseTokensAre404(bool secured)
    {
        await using var factory = new CookbookWebFactory(settings: secured ? TestOwner.Settings() : null);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);
        const string token = "abcdefghijklmnopqrstuv";
        await factory.QueryAsync(db => db.Recipes.ExecuteUpdateAsync(s => s.SetProperty(r => r.ShareToken, token), Ct));
        using var client = factory.CreateClient(NoRedirects);

        string[] paths = ["/s/zzzzzzzzzzzzzzzzzzzzzz", "/s/not-a-token", "/s/%20", $"/s/{token.ToUpperInvariant()}"];
        foreach (var path in paths)
        {
            using var response = await GetAsync(client, path);
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, path);
        }
    }

    [Fact]
    public async Task DeletingTheRecipeKillsItsLink()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);
        var recipe = TestRecipes.Valid("Banitsa");
        await factory.SeedAsync(recipe);
        var token = await ShareAndGetTokenAsync(client, recipe.Id);

        using var delete = await Forms.PostAsync(client, $"/recipes/{recipe.Id}/delete", []);
        using var response = await GetAsync(client, $"/s/{token}");

        delete.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [GeneratedRegex("href=\"/s/([^\"]+)\"")]
    private static partial Regex ShareLink();
}
