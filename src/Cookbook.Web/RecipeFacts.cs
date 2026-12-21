using Cookbook.Core.Recipes;
using Cookbook.Core.Text;

namespace Cookbook.Web;

internal static class RecipeFacts
{
    /// <summary>"Порции: 4 · Подготовка 15 мин · …" for the details and public pages (SPEC §6.7, §6.12); unset parts are omitted.</summary>
    public static string For(Recipe recipe)
    {
        var facts = new List<string>();
        if (recipe.Servings is { } servings) { facts.Add($"Порции: {servings}"); }
        if (recipe.PrepMinutes is { } prep) { facts.Add($"Подготовка {Durations.Format(prep)}"); }
        if (recipe.CookMinutes is { } cook) { facts.Add($"Готвене {Durations.Format(cook)}"); }
        if (recipe.TotalMinutes is { } total) { facts.Add($"Общо {Durations.Format(total)}"); }
        return string.Join(" · ", facts);
    }
}
