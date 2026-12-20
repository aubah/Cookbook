using Cookbook.Core.Parsing;

namespace Cookbook.Tests.Infrastructure;

/// <summary>The only parser tests ever use (no network). Returns <see cref="Result"/> and records calls.</summary>
public sealed class FakeRecipeParser : IRecipeParser
{
    public bool IsConfigured { get; set; } = true;

    public ParseResult Result { get; set; } = new ParseResult.NotARecipe();

    public List<string> Calls { get; } = [];

    public Task<ParseResult> ParseAsync(string sourceText, CancellationToken ct)
    {
        Calls.Add(sourceText);
        return Task.FromResult(Result);
    }
}
