using Cookbook.Infrastructure.Settings;
using Cookbook.Web.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web.Controllers;

/// <summary>SPEC §6.10: the app-wide "Show tags" setting.</summary>
public sealed class SettingsController(SettingsStore settings) : Controller
{
    [HttpGet("/settings")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(new SettingsViewModel(await settings.GetShowTagsAsync(cancellationToken)));

    /// <summary>An unchecked checkbox is not posted, so absent means off.</summary>
    [HttpPost("/settings")]
    public async Task<IActionResult> Save([FromForm] bool showTags, CancellationToken cancellationToken)
    {
        await settings.SetShowTagsAsync(showTags, cancellationToken);
        return this.SeeOther("/settings");
    }
}
