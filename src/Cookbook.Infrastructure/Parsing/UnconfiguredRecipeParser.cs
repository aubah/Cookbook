using Cookbook.Core.Parsing;

namespace Cookbook.Infrastructure.Parsing;

/// <summary>Registered when <c>Gemini:ApiKey</c> is not set (SPEC §5.2): every parse fails with NotConfigured.</summary>
public sealed class UnconfiguredRecipeParser : IRecipeParser
{
    public const string Message = "AI parsing is not configured: set Gemini:ApiKey with dotnet user-secrets.";

    public bool IsConfigured => false;

    public Task<ParseResult> ParseAsync(string sourceText, CancellationToken ct) =>
        Task.FromResult<ParseResult>(new ParseResult.Failure(ParseFailureKind.NotConfigured, Message));
}
