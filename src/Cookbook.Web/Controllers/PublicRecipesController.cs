using Cookbook.Infrastructure.Recipes;
using Cookbook.Infrastructure.Settings;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web.Controllers;

/// <summary>SPEC §6.11: the public, read-only page behind a recipe's share link. Anonymous even with authentication on.</summary>
[AllowAnonymous]
public sealed class PublicRecipesController(RecipeStore store, SettingsStore settings) : Controller
{
    private const int TokenLength = 22;

    [HttpGet("/s/{token}")]
    public async Task<IActionResult> Show(string? token, CancellationToken cancellationToken)
    {
        // Every miss, malformed or blank (model binding makes a whitespace value null), is the same bare 404.
        if (token is not { Length: TokenLength }
            || await store.FindByShareTokenAsync(token, cancellationToken) is not { } recipe)
        {
            return NotFound();
        }

        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        return View(new PublicRecipeViewModel(recipe, await settings.GetShowTagsAsync(cancellationToken)));
    }
}
