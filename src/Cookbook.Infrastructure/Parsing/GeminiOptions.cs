namespace Cookbook.Infrastructure.Parsing;

/// <summary>The <c>Gemini</c> config section (SPEC §2.6). <see cref="ApiKey"/> comes only from user-secrets.</summary>
public sealed class GeminiOptions
{
    public const string Section = "Gemini";

    public string? ApiKey { get; set; }

    public string Model { get; set; } = "gemini-3.1-flash-lite";

    public Uri BaseUrl { get; set; } = new("https://generativelanguage.googleapis.com/v1beta/");

    public int TimeoutSeconds { get; set; } = 60;
}
