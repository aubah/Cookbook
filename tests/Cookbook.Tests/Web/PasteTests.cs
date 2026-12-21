using System.Net;
using System.Text.RegularExpressions;
using Cookbook.Core.Editing;
using Cookbook.Core.Parsing;
using Cookbook.Infrastructure.Parsing;
using Cookbook.Tests.Core;
using Cookbook.Tests.Infrastructure;
using Cookbook.Web.Startup;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cookbook.Tests.Web;

public sealed partial class PasteTests
{
    private const string Paste = "Sure! Here is a great recipe:\n\nПиле на скара\n- 1.5 tbsp olive oil\n\nWant a side dish too?";

    private static HttpClient Client(CookbookWebFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<HttpResponseMessage> PostPasteAsync(HttpClient client, string text) =>
        Forms.PostAsync(client, "/paste", [new("sourceText", text)]);

    private static Task<string> BodyAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task PastePageHasFormAndNoNoticeWhenConfigured()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        var html = await client.GetStringAsync(new Uri("/paste", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain("name=\"sourceText\"");
        html.ShouldContain("action=\"/paste\"");
        html.ShouldNotContain("AI разпознаването не е настроено");
    }

    [Fact]
    public async Task OneRecipePrefillsTheEditorAndCarriesTheSourceText()
    {
        await using var factory = new CookbookWebFactory();
        factory.Parser.Result = new ParseResult.Success([ParsedRecipeDraftsTests.Grilled()]);
        using var client = Client(factory);

        using var response = await PostPasteAsync(client, Paste);
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.Parser.Calls.ShouldBe([Paste]);
        html.ShouldContain("action=\"/recipes\"");
        html.ShouldContain("name=\"Title\" value=\"Пиле на скара\"");
        html.ShouldContain("value=\"1.5\"");
        html.ShouldContain("value=\"с.л.\"");
        html.ShouldContain("value=\"1–2\"");
        html.ShouldContain("value=\"скилидка\"");
        html.ShouldContain("value=\"olive oil\"");
        html.ShouldContain(">Mix the marinade.</textarea>");
        html.ShouldContain("value=\"grill, скара\"");
        CreateRecipeTests.CountOf(html, "name=\"Ingredients.Index\"").ShouldBe(3);
        HiddenSourceText(html).ShouldBe(Paste);
        html.ShouldContain("<pre class=\"source-text\">Sure! Here is a great recipe:");
    }

    [Fact]
    public async Task SavingStoresTheSourceTextVerbatim()
    {
        const string verbatim = "  Sure!\r\n\r\nПиле на скара  \n\t- oil\n";
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var fields = Forms.RecipeFields(RecipeValidatorTests.ValidDraft());
        fields.Add(new("SourceText", verbatim));

        using var response = await Forms.PostAsync(client, "/recipes", fields);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        (await factory.QueryAsync(db => db.Recipes.Select(r => r.SourceText).SingleAsync(TestContext.Current.CancellationToken)))
            .ShouldBe(verbatim);
    }

    [Fact]
    public async Task SourceTextIsKeptOnA422ReRender()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var draft = RecipeValidatorTests.ValidDraft();
        draft.Title = "";
        var fields = Forms.RecipeFields(draft);
        fields.Add(new("SourceText", Paste));

        using var response = await Forms.PostAsync(client, "/recipes", fields);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        HiddenSourceText(await BodyAsync(response)).ShouldBe(Paste);
    }

    [Fact]
    public async Task SourceTextOver20000CharsIsRejectedOnSave()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);
        var fields = Forms.RecipeFields(RecipeValidatorTests.ValidDraft());
        fields.Add(new("SourceText", new string('x', 20001)));

        using var response = await Forms.PostAsync(client, "/recipes", fields);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task TwoRecipesShowAPickerAndPickingTheSecondPrefillsItsData()
    {
        await using var factory = new CookbookWebFactory();
        var second = ParsedRecipeDraftsTests.Grilled("Кебапчета") with { Servings = 6 };
        factory.Parser.Result = new ParseResult.Success([ParsedRecipeDraftsTests.Grilled(), second]);
        using var client = Client(factory);

        using var picker = await PostPasteAsync(client, Paste);
        var html = await BodyAsync(picker);

        picker.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("Пиле на скара");
        html.ShouldContain("Кебапчета");
        html.ShouldContain("Съставки: 3, стъпки: 2");
        var candidates = Candidates(html);
        candidates.Count.ShouldBe(2);
        CreateRecipeTests.CountOf(html, "action=\"/paste/pick\"").ShouldBe(2);

        using var pick = await Forms.PostAsync(client, "/paste/pick", [new("sourceText", Paste), new("candidate", candidates[1])]);
        var editor = await BodyAsync(pick);

        pick.StatusCode.ShouldBe(HttpStatusCode.OK);
        editor.ShouldContain("name=\"Title\" value=\"Кебапчета\"");
        editor.ShouldContain("name=\"Servings\" value=\"6\"");
        HiddenSourceText(editor).ShouldBe(Paste);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("")]
    public async Task PickWithInvalidCandidateIs400(string candidate)
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        using var response = await Forms.PostAsync(client, "/paste/pick", [new("sourceText", Paste), new("candidate", candidate)]);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task NotARecipeIs422WithMessageAndPastePreserved()
    {
        await using var factory = new CookbookWebFactory();
        factory.Parser.Result = new ParseResult.NotARecipe();
        using var client = Client(factory);

        using var response = await PostPasteAsync(client, Paste);
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("Това не прилича на рецепта.");
        PastedText(html).ShouldBe(Paste);
        html.ShouldContain("action=\"/paste/manual\"");
    }

    [Fact]
    public async Task APasteStartingWithANewlineSurvivesTheReRender()
    {
        await using var factory = new CookbookWebFactory();
        factory.Parser.Result = new ParseResult.NotARecipe();
        using var client = Client(factory);

        using var response = await PostPasteAsync(client, "\n" + Paste);

        PastedText(await BodyAsync(response)).ShouldBe("\n" + Paste);
    }

    [Theory]
    [InlineData(ParseFailureKind.QuotaExceeded, HttpStatusCode.TooManyRequests)]
    [InlineData(ParseFailureKind.NotConfigured, HttpStatusCode.ServiceUnavailable)]
    [InlineData(ParseFailureKind.Unavailable, HttpStatusCode.BadGateway)]
    [InlineData(ParseFailureKind.Rejected, HttpStatusCode.BadGateway)]
    [InlineData(ParseFailureKind.InvalidResponse, HttpStatusCode.BadGateway)]
    public async Task EachFailureKindHasItsStatusMessageAndKeepsThePaste(ParseFailureKind kind, HttpStatusCode status)
    {
        await using var factory = new CookbookWebFactory();
        factory.Parser.Result = new ParseResult.Failure(kind, $"Failure message for {kind}.");
        using var client = Client(factory);

        using var response = await PostPasteAsync(client, Paste);
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(status);
        html.ShouldContain($"Failure message for {kind}.");
        PastedText(html).ShouldBe(Paste);
        html.ShouldContain("action=\"/paste/manual\"");
        ManualFormSourceText(html).ShouldBe(Paste);
    }

    [Fact]
    public async Task EnterManuallyGivesAnEmptyEditorCarryingThePaste()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        using var response = await Forms.PostAsync(client, "/paste/manual", [new("sourceText", Paste)]);
        var html = await BodyAsync(response);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("name=\"Title\"");
        html.ShouldNotContain("name=\"Title\" value=");
        CreateRecipeTests.CountOf(html, "name=\"Ingredients.Index\"").ShouldBe(1);
        HiddenSourceText(html).ShouldBe(Paste);
        factory.Parser.Calls.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("", "Първо поставете текст.")]
    [InlineData("   \n ", "Първо поставете текст.")]
    public async Task EmptyPasteIs422WithoutCallingTheParser(string text, string message)
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        using var response = await PostPasteAsync(client, text);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await BodyAsync(response)).ShouldContain(message);
        factory.Parser.Calls.ShouldBeEmpty();
    }

    [Fact]
    public async Task PasteOver20000CharsIs422WithoutCallingTheParserButExactly20000IsParsed()
    {
        await using var factory = new CookbookWebFactory();
        using var client = Client(factory);

        using var tooLong = await PostPasteAsync(client, new string('x', 20001));
        using var limit = await PostPasteAsync(client, new string('x', 20000));

        tooLong.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await BodyAsync(tooLong)).ShouldContain("Текстът е твърде дълъг (максимум 20000 знака).");
        factory.Parser.Calls.Count.ShouldBe(1);
        factory.Parser.Calls[0].Length.ShouldBe(20000);
    }

    [Fact]
    public async Task InvalidParsedDataPrefillsAndSavingGives422WithThoseErrors()
    {
        await using var factory = new CookbookWebFactory();
        var bad = ParsedRecipeDraftsTests.Grilled() with
        {
            Servings = 0,
            Ingredients = [new ParsedIngredient(null, 2m, null, "g", null, null)],
        };
        factory.Parser.Result = new ParseResult.Success([bad]);
        using var client = Client(factory);

        using var prefill = await PostPasteAsync(client, Paste);
        var editor = await BodyAsync(prefill);
        prefill.StatusCode.ShouldBe(HttpStatusCode.OK);
        editor.ShouldContain("name=\"Servings\" value=\"0\"");

        var draft = ParsedRecipeDrafts.ToDraft(bad);
        draft.Ingredients[0].Key = "k1";
        draft.Steps[0].Key = "s1";
        draft.Steps[1].Key = "s2";
        var fields = Forms.RecipeFields(draft);
        fields.Add(new("SourceText", Paste));
        using var save = await Forms.PostAsync(client, "/recipes", fields);
        var html = await BodyAsync(save);

        save.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        html.ShouldContain("Полето „Порции“ трябва да е цяло число от 1 до 1000.");
        html.ShouldContain("Името е задължително.");
        (await factory.QueryAsync(db => db.Recipes.CountAsync(TestContext.Current.CancellationToken))).ShouldBe(0);
    }

    [Fact]
    public async Task NotConfiguredParserShowsTheNotice()
    {
        await using var factory = new CookbookWebFactory();
        factory.Parser.IsConfigured = false;
        using var client = Client(factory);

        var html = await client.GetStringAsync(new Uri("/paste", UriKind.Relative), TestContext.Current.CancellationToken);

        html.ShouldContain("AI разпознаването не е настроено: задайте Gemini:ApiKey с dotnet user-secrets.");
        html.ShouldContain("name=\"sourceText\"");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ProductionResolvesTheUnconfiguredParserWithoutAKey(string? key)
    {
        var settings = new Dictionary<string, string?> { ["Gemini:ApiKey"] = key };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddRecipeParser(configuration);
        await using var provider = services.BuildServiceProvider();

        var parser = provider.GetRequiredService<IRecipeParser>().ShouldBeOfType<UnconfiguredRecipeParser>();

        parser.IsConfigured.ShouldBeFalse();
        var result = await parser.ParseAsync("anything", TestContext.Current.CancellationToken);
        result.ShouldBe(new ParseResult.Failure(ParseFailureKind.NotConfigured, UnconfiguredRecipeParser.Message));
    }

    private static string HiddenSourceText(string html) =>
        WebUtility.HtmlDecode(HiddenSourceTextField().Match(html) is { Success: true } m ? m.Groups[1].Value : throw new ShouldAssertException("hidden SourceText not found"));

    private static string PastedText(string html) =>
        WebUtility.HtmlDecode(PasteTextarea().Match(html) is { Success: true } m ? m.Groups[1].Value : throw new ShouldAssertException("paste textarea not found"));

    private static string ManualFormSourceText(string html) =>
        WebUtility.HtmlDecode(ManualForm().Match(html) is { Success: true } m ? m.Groups[1].Value : throw new ShouldAssertException("manual form not found"));

    private static List<string> Candidates(string html) =>
        CandidateField().Matches(html).Select(m => WebUtility.HtmlDecode(m.Groups[1].Value)).ToList();

    [GeneratedRegex("""<input type="hidden" name="SourceText" value="([^"]*)" />""")]
    private static partial Regex HiddenSourceTextField();

    [GeneratedRegex("""<textarea name="sourceText"[^>]*>\r?\n([^<]*)</textarea>""")]
    private static partial Regex PasteTextarea();

    [GeneratedRegex("""action="/paste/manual">[\s\S]*?name="sourceText" value="([^"]*)" />""")]
    private static partial Regex ManualForm();

    [GeneratedRegex("""name="candidate" value="([^"]*)" />""")]
    private static partial Regex CandidateField();
}
