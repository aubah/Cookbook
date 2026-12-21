using Cookbook.Core.Recipes;
using Cookbook.Core.Text;

namespace Cookbook.Web;

internal static class RecipeFacts
{
    /// <summary>"Serves 4 · Prep 15 min · …" for the details and public pages (SPEC §6.7); unset parts are omitted.</summary>
    public static string For(Recipe recipe)
    {
        var facts = new List<string>();
        if (recipe.Servings is { } servings) { facts.Add($"Serves {servings}"); }
        if (recipe.PrepMinutes is { } prep) { facts.Add($"Prep {Durations.Format(prep)}"); }
        if (recipe.CookMinutes is { } cook) { facts.Add($"Cook {Durations.Format(cook)}"); }
        if (recipe.TotalMinutes is { } total) { facts.Add($"Total {Durations.Format(total)}"); }
        return string.Join(" · ", facts);
    }
}
