using Cookbook.Core.Recipes;

namespace Cookbook.Web.Models;

public sealed record PublicRecipeViewModel(Recipe Recipe, bool ShowTags);
