using Cookbook.Core.Parsing;
using Cookbook.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Cookbook.Tests.Architecture;

/// <summary>No test can reach the AI service: the web factory's parser is always the fake.</summary>
public sealed class NoNetworkTests
{
    [Fact(DisplayName = "Tests_ParserIsAlwaysTheFake")]
    public async Task ParserIsAlwaysTheFake()
    {
        await using var factory = new CookbookWebFactory(services => services.AddSingleton<IRecipeParser>(new FakeRecipeParser()));
        await using var scope = factory.Services.CreateAsyncScope();

        scope.ServiceProvider.GetRequiredService<IRecipeParser>().ShouldBeSameAs(factory.Parser);
    }
}
