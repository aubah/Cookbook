namespace Cookbook.Core.Parsing;

/// <summary>SPEC §5.1: <see cref="Success"/> (≥ 1 recipe), <see cref="NotARecipe"/> or <see cref="Failure"/>.</summary>
public abstract record ParseResult
{
    private ParseResult()
    {
    }

    public sealed record Success(IReadOnlyList<ParsedRecipe> Recipes) : ParseResult;

    public sealed record NotARecipe : ParseResult;

    public sealed record Failure(ParseFailureKind Kind, string Message) : ParseResult;
}

public enum ParseFailureKind
{
    NotConfigured,
    QuotaExceeded,
    Unavailable,
    Rejected,
    InvalidResponse,
}
