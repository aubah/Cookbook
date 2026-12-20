using System.Text.Json;
using Cookbook.Core.Editing;
using Cookbook.Core.Parsing;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web.Controllers;

/// <summary>Paste → parse → editor (SPEC §6.2, §6.5). Every non-success page keeps the paste and offers manual entry.</summary>
public sealed class PasteController(IRecipeParser parser) : Controller
{
    public const string NotARecipeMessage = "This doesn't look like a recipe.";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("/paste")]
    public IActionResult Index() => PasteForm(null, null, offerManualEntry: false, StatusCodes.Status200OK);

    [HttpPost("/paste")]
    public async Task<IActionResult> Parse([FromForm] string? sourceText, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourceText))
        {
            return PasteForm(sourceText, "Paste some text first.", offerManualEntry: false, StatusCodes.Status422UnprocessableEntity);
        }

        if (sourceText.Length > Limits.MaxSourceText)
        {
            return PasteForm(
                sourceText,
                $"The paste is too long (max {Limits.MaxSourceText} characters).",
                offerManualEntry: false,
                StatusCodes.Status422UnprocessableEntity);
        }

        return await parser.ParseAsync(sourceText, cancellationToken) switch
        {
            ParseResult.Success { Recipes: [var single] } => this.Editor(ParsedRecipeDrafts.ToDraft(single), sourceText),
            ParseResult.Success success => View(
                "Picker",
                new PickerViewModel(sourceText, success.Recipes.Select(r => new PickerCandidate(r, JsonSerializer.Serialize(r, JsonOptions))).ToList())),
            ParseResult.Failure failure => PasteForm(sourceText, failure.Message, offerManualEntry: true, StatusFor(failure.Kind)),
            _ => PasteForm(sourceText, NotARecipeMessage, offerManualEntry: true, StatusCodes.Status422UnprocessableEntity),
        };
    }

    [HttpPost("/paste/pick")]
    public IActionResult Pick([FromForm] string? sourceText, [FromForm] string? candidate)
    {
        ParsedRecipe? recipe;
        try
        {
            recipe = string.IsNullOrWhiteSpace(candidate) ? null : JsonSerializer.Deserialize<ParsedRecipe>(candidate, JsonOptions);
        }
        catch (JsonException)
        {
            recipe = null;
        }

        return recipe is null ? BadRequest() : this.Editor(ParsedRecipeDrafts.ToDraft(recipe), sourceText);
    }

    [HttpPost("/paste/manual")]
    public IActionResult Manual([FromForm] string? sourceText) => this.Editor(RowKeys.EmptyDraft(), sourceText);

    private static int StatusFor(ParseFailureKind kind) => kind switch
    {
        ParseFailureKind.QuotaExceeded => StatusCodes.Status429TooManyRequests,
        ParseFailureKind.NotConfigured => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status502BadGateway,
    };

    private ViewResult PasteForm(string? sourceText, string? message, bool offerManualEntry, int statusCode)
    {
        var result = View("Index", new PasteViewModel(sourceText, message, parser.IsConfigured, offerManualEntry));
        result.StatusCode = statusCode;
        return result;
    }
}
