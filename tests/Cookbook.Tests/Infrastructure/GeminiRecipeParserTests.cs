using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cookbook.Core.Parsing;
using Cookbook.Infrastructure.Parsing;
using Cookbook.Web.Startup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cookbook.Tests.Infrastructure;

public sealed class GeminiRecipeParserTests
{
    private const string Key = "test-key-123";
    private const string Paste = "Sure! Пиле на скара: 2 с.л. олио. Grill it.";

    private static readonly GeminiOptions Options = new()
    {
        ApiKey = Key,
        Model = "test-model",
        BaseUrl = new Uri("https://gemini.example.test/v1beta/"),
        TimeoutSeconds = 30,
    };

    private const string OneRecipeJson = """
        {"recipes":[{"title":"Пиле на скара","description":null,"servings":4,"prepMinutes":15,"cookMinutes":null,"totalMinutes":35,
          "ingredients":[
            {"group":"Marinade","quantity":0.5,"quantityMax":null,"unit":"tbsp","name":"олио","note":null},
            {"group":null,"quantity":1,"quantityMax":2,"unit":"clove","name":"garlic","note":"crushed"},
            {"group":null,"quantity":null,"quantityMax":null,"unit":null,"name":"salt","note":"to taste"}],
          "steps":[{"section":"Prep","text":"Mix."},{"section":null,"text":"Grill."}],
          "tags":["скара","chicken"],"notes":"Rest it."}]}
        """;

    internal static string GeminiBody(string text, string finishReason = "STOP") =>
        new JsonObject
        {
            ["candidates"] = new JsonArray(new JsonObject
            {
                ["content"] = new JsonObject
                {
                    ["role"] = "model",
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = text }),
                },
                ["finishReason"] = finishReason,
            }),
        }.ToJsonString();

    private static (GeminiRecipeParser Parser, FakeHttpHandler Handler, ListLogger<GeminiRecipeParser> Logger) Create(
        GeminiOptions? options = null,
        params Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>[] script)
    {
        var handler = new FakeHttpHandler(script);
        var logger = new ListLogger<GeminiRecipeParser>();
        var parser = new GeminiRecipeParser(new HttpClient(handler), options ?? Options, TimeProvider.System, logger);
        return (parser, handler, logger);
    }

    [Fact]
    public async Task RequestHasTheSpecShape()
    {
        var (parser, handler, _) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody(OneRecipeJson)));

        await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        var request = handler.Requests.ShouldHaveSingleItem();
        request.Method.ShouldBe(HttpMethod.Post);
        request.Uri.ShouldBe(new Uri("https://gemini.example.test/v1beta/models/test-model:generateContent"));
        request.ApiKey.ShouldBe(Key);
        request.Uri.ToString().ShouldNotContain(Key);

        var body = JsonNode.Parse(request.Body)!;
        var config = body["generationConfig"]!;
        config["responseMimeType"]!.GetValue<string>().ShouldBe("application/json");
        config["temperature"]!.GetValue<double>().ShouldBe(0);
        config["responseSchema"]!["required"]!.AsArray().Select(n => n!.GetValue<string>()).ShouldBe(["recipes"]);
        config["responseSchema"]!["properties"]!["recipes"]!["items"]!["properties"]!["ingredients"].ShouldNotBeNull();
        var instruction = body["systemInstruction"]!["parts"]![0]!["text"]!.GetValue<string>();
        instruction.ShouldContain("Never translate");
        instruction.ShouldContain("{\"recipes\": []}");
        var content = body["contents"]!.AsArray().ShouldHaveSingleItem()!;
        content["role"]!.GetValue<string>().ShouldBe("user");
        content["parts"]![0]!["text"]!.GetValue<string>().ShouldBe(Paste);
    }

    [Fact]
    public async Task SuccessMapsEveryField()
    {
        var (parser, _, _) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody(OneRecipeJson)));

        var result = await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        var recipe = result.ShouldBeOfType<ParseResult.Success>().Recipes.ShouldHaveSingleItem();
        recipe.Title.ShouldBe("Пиле на скара");
        recipe.Description.ShouldBeNull();
        (recipe.Servings, recipe.PrepMinutes, recipe.CookMinutes, recipe.TotalMinutes).ShouldBe((4, 15, null, 35));
        recipe.Ingredients.ShouldBe(
        [
            new ParsedIngredient("Marinade", 0.5m, null, "tbsp", "олио", null),
            new ParsedIngredient(null, 1m, 2m, "clove", "garlic", "crushed"),
            new ParsedIngredient(null, null, null, null, "salt", "to taste"),
        ]);
        recipe.Steps.ShouldBe([new ParsedStep("Prep", "Mix."), new ParsedStep(null, "Grill.")]);
        recipe.Tags.ShouldBe(["скара", "chicken"]);
        recipe.Notes.ShouldBe("Rest it.");
    }

    [Fact]
    public async Task AnswerSplitAcrossPartsIsJoinedAndThoughtPartsIgnored()
    {
        var half = OneRecipeJson.Length / 2;
        var body = new JsonObject
        {
            ["candidates"] = new JsonArray(new JsonObject
            {
                ["content"] = new JsonObject
                {
                    ["parts"] = new JsonArray(
                        new JsonObject { ["text"] = "Let me think about this recipe...", ["thought"] = true },
                        new JsonObject { ["text"] = OneRecipeJson[..half] },
                        new JsonObject { ["text"] = OneRecipeJson[half..] }),
                },
                ["finishReason"] = "STOP",
            }),
        }.ToJsonString();
        var (parser, handler, _) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, body));

        var result = await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ParseResult.Success>().Recipes.ShouldHaveSingleItem().Title.ShouldBe("Пиле на скара");
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task BaseUrlWithoutTrailingSlashKeepsItsLastSegment()
    {
        var options = new GeminiOptions { ApiKey = Key, Model = "m", BaseUrl = new Uri("https://gemini.example.test/v1beta") };
        var (parser, handler, _) = Create(options, FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody(OneRecipeJson)));

        await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        handler.Requests.ShouldHaveSingleItem().Uri.ShouldBe(new Uri("https://gemini.example.test/v1beta/models/m:generateContent"));
    }

    [Fact]
    public async Task EmptyRecipesIsNotARecipe()
    {
        var (parser, handler, _) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody("""{"recipes": []}""")));

        (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.NotARecipe>();
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task InvalidThenValidSucceedsAfterTwoCalls()
    {
        var (parser, handler, _) = Create(
            script: [FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody("{not json")), FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody(OneRecipeJson))]);

        (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.Success>();
        handler.Requests.Count.ShouldBe(2);
        handler.Requests[1].Body.ShouldBe(handler.Requests[0].Body);
    }

    [Theory]
    [InlineData("invalid-json")]
    [InlineData("safety")]
    [InlineData("missing-recipes")]
    [InlineData("no-candidates")]
    [InlineData("body-not-json")]
    [InlineData("wrong-types")]
    public async Task InvalidTwiceIsInvalidResponseAfterTwoCalls(string kind)
    {
        var body = kind switch
        {
            "invalid-json" => GeminiBody("{not json"),
            "safety" => GeminiBody(OneRecipeJson, finishReason: "SAFETY"),
            "missing-recipes" => GeminiBody("""{"dishes": []}"""),
            "no-candidates" => """{"candidates": []}""",
            "body-not-json" => "<html>oops</html>",
            "wrong-types" => GeminiBody("""{"recipes": [{"title": "x", "servings": "four", "ingredients": [], "steps": []}]}"""),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var (parser, handler, _) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, body));

        var result = await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        result.ShouldBeOfType<ParseResult.Failure>().Kind.ShouldBe(ParseFailureKind.InvalidResponse);
        handler.Requests.Count.ShouldBe(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, ParseFailureKind.QuotaExceeded)]
    [InlineData(HttpStatusCode.BadRequest, ParseFailureKind.Rejected)]
    [InlineData(HttpStatusCode.Unauthorized, ParseFailureKind.Rejected)]
    [InlineData(HttpStatusCode.Forbidden, ParseFailureKind.Rejected)]
    [InlineData(HttpStatusCode.NotFound, ParseFailureKind.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, ParseFailureKind.Unavailable)]
    [InlineData(HttpStatusCode.ServiceUnavailable, ParseFailureKind.Unavailable)]
    public async Task StatusCodesMapWithoutRetry(HttpStatusCode status, ParseFailureKind kind)
    {
        var (parser, handler, _) = Create(script: FakeHttpHandler.Respond(status));

        var failure = (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.Failure>();

        failure.Kind.ShouldBe(kind);
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task MessagesMatchTheSpec()
    {
        async Task<string> MessageFor(HttpStatusCode status)
        {
            var (parser, _, _) = Create(script: FakeHttpHandler.Respond(status));
            return (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.Failure>().Message;
        }

        (await MessageFor(HttpStatusCode.TooManyRequests)).ShouldBe("Безплатната квота е изчерпана. Опитайте по-късно.");
        (await MessageFor(HttpStatusCode.Forbidden)).ShouldBe("AI услугата отхвърли заявката (HTTP 403). Проверете Gemini:ApiKey и Gemini:Model.");
        (await MessageFor(HttpStatusCode.BadGateway)).ShouldBe("AI услугата не е достъпна. Опитайте отново.");
    }

    [Fact]
    public async Task NetworkErrorIsUnavailableWithoutRetry()
    {
        var (parser, handler, _) = Create(script: FakeHttpHandler.Throw(new HttpRequestException("connection refused")));

        var failure = (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.Failure>();

        failure.Kind.ShouldBe(ParseFailureKind.Unavailable);
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ExceedingTheTimeoutIsUnavailableWithoutRetry()
    {
        var options = new GeminiOptions { ApiKey = Key, Model = "m", BaseUrl = Options.BaseUrl, TimeoutSeconds = 1 };
        var (parser, handler, _) = Create(options, FakeHttpHandler.Hang());

        var failure = (await parser.ParseAsync(Paste, TestContext.Current.CancellationToken)).ShouldBeOfType<ParseResult.Failure>();

        failure.Kind.ShouldBe(ParseFailureKind.Unavailable);
        handler.Requests.Count.ShouldBe(1);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        var (parser, _, _) = Create(script: FakeHttpHandler.Hang());
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cts.CancelAfter(TimeSpan.FromMilliseconds(100));

        await Should.ThrowAsync<OperationCanceledException>(() => parser.ParseAsync(Paste, cts.Token));
    }

    [Fact]
    public async Task LogsOneInformationLineWithoutPasteResponseOrKey()
    {
        var (parser, _, logger) = Create(script: FakeHttpHandler.Respond(HttpStatusCode.OK, GeminiBody(OneRecipeJson)));

        await parser.ParseAsync(Paste, TestContext.Current.CancellationToken);

        var info = logger.Entries.Where(e => e.Level >= LogLevel.Information).ToList();
        var line = info.ShouldHaveSingleItem().Message;
        line.ShouldContain("Success");
        line.ShouldContain("test-model");
        line.ShouldContain("1 recipe");
        logger.Entries.ShouldAllBe(e => !e.Message.Contains(Key, StringComparison.Ordinal));
        info.ShouldAllBe(e => !e.Message.Contains("Пиле", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WithAKeyProductionResolvesTheGeminiParser()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = Key, ["Gemini:Model"] = "configured-model" })
            .Build();
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System).AddRecipeParser(configuration);
        await using var provider = services.BuildServiceProvider();

        var parser = provider.GetRequiredService<IRecipeParser>();

        parser.ShouldBeOfType<GeminiRecipeParser>().IsConfigured.ShouldBeTrue();
        provider.GetRequiredService<GeminiOptions>().Model.ShouldBe("configured-model");
    }

    [Fact]
    public void CommittedAppSettingsContainNoApiKey()
    {
        var web = Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Web");
        var files = Directory.GetFiles(web, "appsettings*.json");

        files.ShouldNotBeEmpty();
        foreach (var file in files)
        {
            JsonNode.Parse(File.ReadAllText(file))!["Gemini"]?["ApiKey"].ShouldBeNull(file);
            File.ReadAllText(file).ShouldNotContain("ApiKey", Case.Insensitive, file);
        }

        var appsettings = JsonElement.Parse(File.ReadAllText(Path.Combine(web, "appsettings.json")));
        appsettings.GetProperty("Gemini").GetProperty("Model").GetString().ShouldNotBeNullOrWhiteSpace();
    }
}
