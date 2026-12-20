using Cookbook.Core.Recipes;
using Cookbook.Infrastructure.Recipes;

namespace Cookbook.Web.Models;

/// <summary>
/// The recipe list (SPEC §6.3). <see cref="AnyRecipes"/> picks the empty state; <see cref="ShowTags"/> is the §6.10
/// setting (when false, <see cref="Tags"/> is empty and <see cref="Tag"/> is null).
/// </summary>
public sealed record RecipeListViewModel(
    IReadOnlyList<Recipe> Recipes, IReadOnlyList<TagCount> Tags, string? Query, string? Tag, bool AnyRecipes, bool ShowTags);
