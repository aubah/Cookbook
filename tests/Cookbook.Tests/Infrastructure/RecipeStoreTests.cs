using Cookbook.Core.Recipes;
using Cookbook.Tests.Web;
using Microsoft.EntityFrameworkCore;

namespace Cookbook.Tests.Infrastructure;

public sealed class RecipeStoreTests
{
    [Fact]
    public async Task DeletingARecipeInTheDatabaseCascadesToChildren()
    {
        await using var factory = new CookbookWebFactory();
        using var _ = factory.CreateClient();
        var recipe = DetailsTests.SampleRecipe();
        var other = DetailsTests.SampleRecipe();
        await factory.SeedAsync(recipe, other);

        await factory.QueryAsync(db => db.Recipes.Where(r => r.Id == recipe.Id).ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        (await factory.QueryAsync(db => db.Set<Ingredient>().CountAsync(i => i.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
        (await factory.QueryAsync(db => db.Set<RecipeStep>().CountAsync(s => s.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
        (await factory.QueryAsync(db => db.Set<RecipeTag>().CountAsync(t => t.RecipeId == recipe.Id, TestContext.Current.CancellationToken))).ShouldBe(0);
        (await factory.QueryAsync(db => db.Set<Ingredient>().CountAsync(i => i.RecipeId == other.Id, TestContext.Current.CancellationToken))).ShouldBe(3);
    }
}
