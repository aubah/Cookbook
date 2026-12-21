using Cookbook.Core.Editing;
using Cookbook.Core.Text;
using Cookbook.Infrastructure.Recipes;
using Cookbook.Infrastructure.Settings;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web.Controllers;

public sealed class RecipesController(RecipeStore store, SettingsStore settings, DisplayTimeZone timeZone) : Controller
{
    /// <summary>
    /// Recipe list, newest first, filtered by <c>q</c> and <c>tag</c> (SPEC §6.3). HTMX → the list partial. While tags
    /// are hidden (§6.10) <c>tag</c> is ignored and no tag counts are loaded.
    /// </summary>
    [HttpGet("/")]
    public async Task<IActionResult> Index([FromQuery] string? q, [FromQuery] string? tag, CancellationToken cancellationToken)
    {
        var showTags = await settings.GetShowTagsAsync(cancellationToken);
        var activeTag = showTags ? tag : null;
        var recipes = await store.ListAsync(q, activeTag, cancellationToken);
        var anyRecipes = recipes.Count > 0 || await store.AnyAsync(cancellationToken);
        if (Request.WantsPartial())
        {
            return PartialView("_RecipeList", new RecipeListViewModel(recipes, [], q, activeTag, anyRecipes, showTags));
        }

        var tags = showTags ? await store.TagCountsAsync(cancellationToken) : [];
        return View(new RecipeListViewModel(recipes, tags, q, activeTag, anyRecipes, showTags));
    }

    [HttpGet("/recipes/new")]
    public IActionResult New() => this.Editor(RowKeys.EmptyDraft(), sourceText: null);

    /// <summary>
    /// Create (SPEC §6.4): 303 to the details page, or 422 with the form as typed (validation errors or the duplicate
    /// warning). <paramref name="sourceText"/> is the original paste, stored verbatim (blank → null).
    /// </summary>
    [HttpPost("/recipes")]
    public async Task<IActionResult> Create(
        [FromForm] RecipeDraft draft, [FromForm] string? sourceText, [FromForm] bool confirmDuplicate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        RowKeys.EnsureKeys(draft);
        var source = string.IsNullOrWhiteSpace(sourceText) ? null : sourceText;
        var validation = RecipeValidator.Validate(draft);
        var errors = new Dictionary<string, string>(validation.Errors, StringComparer.Ordinal);
        if (source is { Length: > Limits.MaxSourceText })
        {
            errors["SourceText"] = $"Изходният текст е твърде дълъг (максимум {Limits.MaxSourceText} знака).";
        }

        if (validation.Content is null || errors.Count > 0)
        {
            return this.Editor(draft, source, errors, StatusCodes.Status422UnprocessableEntity);
        }

        if (!confirmDuplicate
            && await store.FindDuplicateAsync(TitleKey.From(validation.Content.Title), excludeId: null, cancellationToken) is { } duplicate)
        {
            return this.Editor(draft, source, statusCode: StatusCodes.Status422UnprocessableEntity, duplicate: duplicate);
        }

        var id = await store.CreateAsync(validation.Content, source, cancellationToken);
        return this.SeeOther($"/recipes/{id}");
    }

    [HttpGet("/recipes/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } recipe
            ? View(new DetailsViewModel(recipe, timeZone, await settings.GetShowTagsAsync(cancellationToken)))
            : NotFound();

    [HttpGet("/recipes/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } recipe
            ? this.EditEditor(id, RecipeDrafts.FromRecipe(recipe), recipe.SourceText)
            : NotFound();

    /// <summary>
    /// Update (SPEC §6.4): children replaced, <c>UpdatedAt</c> set, <c>CreatedAt</c> and <c>SourceText</c> kept.
    /// The duplicate warning applies only when the title key changes.
    /// </summary>
    [HttpPost("/recipes/{id:int}")]
    public async Task<IActionResult> Update(int id, [FromForm] RecipeDraft draft, [FromForm] bool confirmDuplicate, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (await store.FindAsync(id, cancellationToken) is not { } stored)
        {
            return NotFound();
        }

        RowKeys.EnsureKeys(draft);
        var validation = RecipeValidator.Validate(draft);
        if (validation.Content is null)
        {
            return this.EditEditor(id, draft, stored.SourceText, validation.Errors, StatusCodes.Status422UnprocessableEntity);
        }

        var titleKey = TitleKey.From(validation.Content.Title);
        if (!confirmDuplicate
            && titleKey != stored.TitleKey
            && await store.FindDuplicateAsync(titleKey, excludeId: id, cancellationToken) is { } duplicate)
        {
            return this.EditEditor(id, draft, stored.SourceText, statusCode: StatusCodes.Status422UnprocessableEntity, duplicate: duplicate);
        }

        return await store.UpdateAsync(id, validation.Content, cancellationToken)
            ? this.SeeOther($"/recipes/{id}")
            : NotFound();
    }

    [HttpGet("/recipes/{id:int}/delete")]
    public async Task<IActionResult> ConfirmDelete(int id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } recipe ? View("Delete", recipe) : NotFound();

    /// <summary>Hard delete; children cascade (SPEC §3.1).</summary>
    [HttpPost("/recipes/{id:int}/delete")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken) =>
        await store.DeleteAsync(id, cancellationToken) ? this.SeeOther("/") : NotFound();

    /// <summary>Gives the recipe its permanent share token if it has none (SPEC §6.11); idempotent.</summary>
    [HttpPost("/recipes/{id:int}/share")]
    public async Task<IActionResult> Share(int id, CancellationToken cancellationToken) =>
        await store.GetOrCreateShareTokenAsync(id, cancellationToken) is not null
            ? this.SeeOther($"/recipes/{id}")
            : NotFound();
}
