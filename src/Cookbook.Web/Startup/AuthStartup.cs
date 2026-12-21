using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Cookbook.Web.Startup;

internal static partial class AuthStartup
{
    public const string CookieName = "Cookbook.Auth";
    public const string LoginRateLimit = "login";
    public const string TooManyAttempts = "Твърде много опити. Опитайте отново след минута.";
    public const string FingerprintClaim = "cookbook:owner";

    /// <summary>
    /// Cookie auth plus a fallback policy that is evaluated per request, so "off when no credentials are set" follows
    /// configuration at runtime. Login is rate-limited globally (behind a proxy every client shares one IP).
    /// </summary>
    public static IServiceCollection AddOwnerAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AuthOptions>().Bind(configuration.GetSection(AuthOptions.Section)).ValidateOnStart();
        services.AddSingleton<IValidateOptions<AuthOptions>, AuthOptionsValidator>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(30);
                options.SlidingExpiration = true;
                options.LoginPath = "/login";
                options.Events.OnValidatePrincipal = async context =>
                {
                    var auth = context.HttpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
                    if (context.Principal?.FindFirst(FingerprintClaim)?.Value != auth.Fingerprint())
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                };
                options.Events.OnRedirectToLogin = context =>
                {
                    if (context.Request.IsHtmx())
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.Headers["HX-Redirect"] = "/login";
                    }
                    else
                    {
                        context.Response.Redirect(context.RedirectUri);
                    }

                    return Task.CompletedTask;
                };
            });
        services.AddSingleton<IAuthorizationHandler, OwnerHandler>();
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().AddRequirements(new OwnerRequirement()).Build());
        services.AddRateLimiter(options =>
        {
            options.AddFixedWindowLimiter(LoginRateLimit, window =>
            {
                window.PermitLimit = 5;
                window.Window = TimeSpan.FromMinutes(1);
                window.QueueLimit = 0;
            });
            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await context.HttpContext.Response.WriteAsync(TooManyAttempts, cancellationToken);
            };
        });
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            // Only the scheme, so the cookie is Secure behind a TLS-terminating proxy. Client IPs are not trusted.
            options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });
        return services;
    }

    public static void WarnIfDisabled(this WebApplication app)
    {
        if (!app.Services.GetRequiredService<IOptions<AuthOptions>>().Value.Enabled)
        {
            LogAuthDisabled(app.Logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Authentication is disabled: set Auth:Username and Auth:PasswordHash before exposing the app.")]
    private static partial void LogAuthDisabled(ILogger logger);

    private sealed class OwnerRequirement : IAuthorizationRequirement;

    private sealed class OwnerHandler(IOptions<AuthOptions> options) : AuthorizationHandler<OwnerRequirement>
    {
        protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OwnerRequirement requirement)
        {
            if (!options.Value.Enabled || context.User.Identity?.IsAuthenticated == true)
            {
                context.Succeed(requirement);
            }

            return Task.CompletedTask;
        }
    }
}
