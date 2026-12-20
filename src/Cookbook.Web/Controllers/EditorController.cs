using Cookbook.Core.Editing;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web.Controllers;

/// <summary>HTMX partials: one empty editor row with a fresh key (SPEC §6.2, §6.4).</summary>
public sealed class EditorController : Controller
{
    private static readonly IReadOnlyDictionary<string, string> NoErrors = new Dictionary<string, string>();

    [HttpGet("/editor/ingredient-row")]
    public IActionResult IngredientRow() =>
        PartialView("_IngredientRow", new RowModel<IngredientDraft>(new IngredientDraft { Key = RowKeys.New() }, NoErrors));

    [HttpGet("/editor/step-row")]
    public IActionResult StepRow() =>
        PartialView("_StepRow", new RowModel<StepDraft>(new StepDraft { Key = RowKeys.New() }, NoErrors));
}
