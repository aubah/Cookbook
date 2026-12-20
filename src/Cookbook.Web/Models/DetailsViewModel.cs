using Cookbook.Core.Recipes;

namespace Cookbook.Web.Models;

public sealed record DetailsViewModel(Recipe Recipe, DisplayTimeZone TimeZone, bool ShowTags);
