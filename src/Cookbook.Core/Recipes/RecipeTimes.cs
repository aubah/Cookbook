namespace Cookbook.Core.Recipes;

public static class RecipeTimes
{
    /// <summary>SPEC §6.3: <c>TotalMinutes</c>, else prep + cook when both are set, else null.</summary>
    public static int? EffectiveTotalMinutes(Recipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.TotalMinutes ?? (recipe.PrepMinutes + recipe.CookMinutes);
    }
}
