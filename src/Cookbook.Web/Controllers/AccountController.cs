using System.Security.Claims;
using Cookbook.Web.Models;
using Cookbook.Web.Startup;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Cookbook.Web.Controllers;

/// <summary>SPEC §6.8: sign in as the configured owner, sign out.</summary>
[AllowAnonymous]
public sealed partial class AccountController(IOptions<AuthOptions> options, ILogger<AccountController> logger) : Controller
{
    public const string WrongCredentials = "Грешно потребителско име или парола.";
    private const int MaxLoggedUsername = 64;

    [HttpGet("/login")]
    public IActionResult Login([FromQuery] string? returnUrl) =>
        options.Value.Enabled ? View(new LoginViewModel(returnUrl, null, null)) : this.SeeOther("/");

    [HttpPost("/login")]
    [EnableRateLimiting(AuthStartup.LoginRateLimit)]
    public async Task<IActionResult> Login(
        [FromForm] string? username, [FromForm] string? password, [FromForm] string? returnUrl)
    {
        var auth = options.Value;
        if (!auth.Enabled)
        {
            return this.SeeOther("/");
        }

        if (!auth.Verify(username, password))
        {
            LogFailedSignIn(logger, ForLog(username));
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return View(new LoginViewModel(returnUrl, username, WrongCredentials));
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, auth.Username!.Trim()), new Claim(AuthStartup.FingerprintClaim, auth.Fingerprint())],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
        return this.SeeOther(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return this.SeeOther("/login");
    }

    /// <summary>Attacker-controlled: truncated, and control characters (CR/LF log injection) replaced.</summary>
    private static string ForLog(string? username)
    {
        var text = username ?? string.Empty;
        text = text.Length > MaxLoggedUsername ? text[..MaxLoggedUsername] : text;
        return string.Concat(text.Select(c => char.IsControl(c) ? '?' : c));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed sign-in for user {User}")]
    private static partial void LogFailedSignIn(ILogger logger, string user);
}
