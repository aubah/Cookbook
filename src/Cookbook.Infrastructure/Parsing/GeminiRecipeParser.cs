using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Cookbook.Core.Parsing;
using Microsoft.Extensions.Logging;

namespace Cookbook.Infrastructure.Parsing;

/// <summary>
/// SPEC §5.3: the only outbound HTTP in the app. Calls Gemini <c>generateContent</c> with structured JSON output,
/// retries once on an invalid response and maps every other problem to a <see cref="ParseResult.Failure"/>.
/// </summary>
public sealed partial class GeminiRecipeParser : IRecipeParser
{
    private const string QuotaMessage = "Безплатната квота е изчерпана. Опитайте по-късно.";
    private const string UnavailableMessage = "AI услугата не е достъпна. Опитайте отново.";
    private const string InvalidMessage = "AI услугата върна неизползваем отговор. Опитайте отново или въведете рецептата ръчно.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly GeminiOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<GeminiRecipeParser> _logger;
    private readonly Uri _endpoint;

    public GeminiRecipeParser(HttpClient http, GeminiOptions options, TimeProvider time, ILogger<GeminiRecipeParser> logger)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.TimeoutSeconds);
        _http = http;
        _options = options;
        _time = time;
        _logger = logger;
        // Without a trailing slash, relative resolution would drop the last segment (e.g. "v1beta").
        var baseUrl = options.BaseUrl.AbsoluteUri.EndsWith('/') ? options.BaseUrl : new Uri(options.BaseUrl.AbsoluteUri + "/");
        _endpoint = new Uri(baseUrl, $"models/{Uri.EscapeDataString(options.Model)}:generateContent");
    }

    public bool IsConfigured => true;

    public async Task<ParseResult> ParseAsync(string sourceText, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        var started = _time.GetTimestamp();
        LogPaste(_logger, sourceText);
        var body = GeminiPrompt.RequestBody(sourceText);

        var result = await AttemptAsync(body, ct);
        if (result is null)
        {
            result = await AttemptAsync(body, ct) ?? new ParseResult.Failure(ParseFailureKind.InvalidResponse, InvalidMessage);
        }

        var outcome = result switch
        {
            ParseResult.Failure failure => failure.Kind.ToString(),
            _ => result.GetType().Name,
        };
        var count = result is ParseResult.Success success ? success.Recipes.Count : 0;
        var durationMs = (long)_time.GetElapsedTime(started).TotalMilliseconds;
        LogParsed(_logger, outcome, count, durationMs, _options.Model);
        return result;
    }

    /// <summary>One call. Returns null when the response is unusable (the caller retries once).</summary>
    private async Task<ParseResult?> AttemptAsync(string body, CancellationToken ct)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(_options.TimeoutSeconds), _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint)
        {
            Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
        };
        request.Headers.Add("x-goog-api-key", _options.ApiKey);

        string responseText;
        HttpStatusCode status;
        try
        {
            using var response = await _http.SendAsync(request, linked.Token);
            status = response.StatusCode;
            responseText = await response.Content.ReadAsStringAsync(linked.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            LogTransportFailure(_logger, "timeout");
            return new ParseResult.Failure(ParseFailureKind.Unavailable, UnavailableMessage);
        }
        catch (HttpRequestException ex)
        {
            LogTransportFailure(_logger, ex.Message);
            return new ParseResult.Failure(ParseFailureKind.Unavailable, UnavailableMessage);
        }

        switch ((int)status)
        {
            case 429:
                return new ParseResult.Failure(ParseFailureKind.QuotaExceeded, QuotaMessage);
            case 400 or 401 or 403 or 404:
                return new ParseResult.Failure(
                    ParseFailureKind.Rejected,
                    string.Create(CultureInfo.InvariantCulture, $"AI услугата отхвърли заявката (HTTP {(int)status}). Проверете Gemini:ApiKey и Gemini:Model."));
            case < 200 or > 299:
                return new ParseResult.Failure(ParseFailureKind.Unavailable, UnavailableMessage);
        }

        LogResponse(_logger, responseText);
        return Interpret(responseText);
    }

    /// <summary>200 body → Success / NotARecipe, or null when it is not a usable §5.5 answer.</summary>
    private static ParseResult? Interpret(string responseText)
    {
        try
        {
            var envelope = JsonSerializer.Deserialize<GenerateContentResponse>(responseText, JsonOptions);
            if (envelope?.Candidates is not [{ FinishReason: "STOP", Content.Parts: { Count: > 0 } parts }, ..])
            {
                return null;
            }

            // The answer may be split across parts; thought parts are not part of it.
            var text = string.Concat(parts.Where(p => p.Thought != true).Select(p => p.Text));
            var answer = JsonSerializer.Deserialize<RecipesAnswer>(text, JsonOptions);
            return answer?.Recipes switch
            {
                null => null,
                [] => new ParseResult.NotARecipe(),
                var recipes when recipes.Any(r => r is null) => null,
                var recipes => new ParseResult.Success(recipes),
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Recipe parse: {Outcome}, {Count} recipe(s), {DurationMs} ms, model {Model}")]
    private static partial void LogParsed(ILogger logger, string outcome, int count, long durationMs, string model);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Gemini call failed: {Reason}")]
    private static partial void LogTransportFailure(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Recipe parse input: {SourceText}")]
    private static partial void LogPaste(ILogger logger, string sourceText);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Gemini response: {Response}")]
    private static partial void LogResponse(ILogger logger, string response);

    private sealed record GenerateContentResponse(IReadOnlyList<Candidate>? Candidates);

    private sealed record Candidate(CandidateContent? Content, string? FinishReason);

    private sealed record CandidateContent(IReadOnlyList<Part>? Parts);

    private sealed record Part(string? Text, bool? Thought);

    private sealed record RecipesAnswer(IReadOnlyList<ParsedRecipe>? Recipes);
}
