using Cookbook.Core.Recipes;
using Cookbook.Infrastructure.Recipes;

namespace Cookbook.Web.Models;

/// <summary>The recipe list (SPEC §6.3). <see cref="AnyRecipes"/> picks the empty state.</summary>
public sealed record RecipeListViewModel(
    IReadOnlyList<Recipe> Recipes, IReadOnlyList<TagCount> Tags, string? Query, string? Tag, bool AnyRecipes);
