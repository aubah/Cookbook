namespace Cookbook.Core.Parsing;

/// <summary>Turns pasted text into zero or more untrusted recipe candidates (SPEC §5.1).</summary>
public interface IRecipeParser
{
    bool IsConfigured { get; }

    Task<ParseResult> ParseAsync(string sourceText, CancellationToken ct);
}
