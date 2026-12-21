using Cookbook.Core.Editing;
using Cookbook.Infrastructure.Recipes;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web;

internal static class Editors
{
    private static readonly IReadOnlyDictionary<string, string> NoErrors = new Dictionary<string, string>();

    /// <summary>The create editor (SPEC §6.4), optionally carrying the original paste as a hidden field.</summary>
    public static ViewResult Editor(
        this Controller controller,
        RecipeDraft draft,
        string? sourceText,
        IReadOnlyDictionary<string, string>? errors = null,
        int statusCode = StatusCodes.Status200OK,
        DuplicateTitle? duplicate = null) =>
        Render(controller, new EditorViewModel(RowKeys.EnsureKeys(draft), errors ?? NoErrors, "/recipes", "Нова рецепта", sourceText, PostsSourceText: true, duplicate), statusCode);

    /// <summary>The edit editor: posts to <c>/recipes/{id}</c>; the stored paste is shown but never posted.</summary>
    public static ViewResult EditEditor(
        this Controller controller,
        int id,
        RecipeDraft draft,
        string? storedSourceText,
        IReadOnlyDictionary<string, string>? errors = null,
        int statusCode = StatusCodes.Status200OK,
        DuplicateTitle? duplicate = null) =>
        Render(controller, new EditorViewModel(RowKeys.EnsureKeys(draft), errors ?? NoErrors, $"/recipes/{id}", "Редактиране на рецепта", storedSourceText, PostsSourceText: false, duplicate), statusCode);

    private static ViewResult Render(Controller controller, EditorViewModel model, int statusCode)
    {
        var result = controller.View("~/Views/Recipes/Editor.cshtml", model);
        result.StatusCode = statusCode;
        return result;
    }
}
