using Cookbook.Core.Parsing;
using Cookbook.Infrastructure.Parsing;

namespace Cookbook.Web.Startup;

internal static class ParserStartup
{
    /// <summary>
    /// SPEC §5.2: <c>Gemini:ApiKey</c> set → <see cref="GeminiRecipeParser"/> (typed <see cref="HttpClient"/>; the
    /// parser enforces its own timeout); unset or blank → <see cref="UnconfiguredRecipeParser"/>.
    /// </summary>
    public static IServiceCollection AddRecipeParser(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection(GeminiOptions.Section).Get<GeminiOptions>() ?? new GeminiOptions();
        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            services.AddSingleton<IRecipeParser, UnconfiguredRecipeParser>();
            return services;
        }

        services.AddSingleton(options);
        services.AddHttpClient<IRecipeParser, GeminiRecipeParser>(client => client.Timeout = Timeout.InfiniteTimeSpan);
        return services;
    }
}
