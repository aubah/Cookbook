using System.Net;
using Cookbook.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.8: optional single-owner authentication with a username and an Identity password hash.</summary>
public sealed class AuthTests
{
    private const string WrongCredentials = "Грешно потребителско име или парола.";
    private static readonly WebApplicationFactoryClientOptions NoRedirects = new() { AllowAutoRedirect = false };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static CookbookWebFactory Secured(Action<IServiceCollection>? services = null) =>
        new(services, TestOwner.Settings());

    private static Task<HttpResponseMessage> LoginAsync(
        HttpClient client, string username = TestOwner.Username, string password = TestOwner.Password, string returnUrl = "/") =>
        Forms.PostAsync(
            client, "/login", [new("username", username), new("password", password), new("returnUrl", returnUrl)], tokenPage: "/login");

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string path) =>
        client.GetAsync(new Uri(path, UriKind.Relative), Ct);

    private static string? AuthCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(c => c.StartsWith("Cookbook.Auth=", StringComparison.Ordinal))
            : null;

    [Fact]
    public async Task WithoutCredentialsLoginRedirectsHomeAndPagesAreOpen()
    {
        await using var factory = new CookbookWebFactory();
        using var client = factory.CreateClient(NoRedirects);

        using var home = await GetAsync(client, "/");
        using var login = await GetAsync(client, "/login");
        using var post = await Forms.PostAsync(client, "/login", [new("username", "x"), new("password", "anything")]);

        home.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await home.Content.ReadAsStringAsync(Ct)).ShouldNotContain("Изход");
        login.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        login.Headers.Location!.OriginalString.ShouldBe("/");
        post.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        post.Headers.Location!.OriginalString.ShouldBe("/");
    }

    [Fact]
    public async Task AnonymousRequestsAreChallenged()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var home = await GetAsync(client, "/");
        using var newRecipe = await GetAsync(client, "/recipes/new");
        using var htmxRequest = new HttpRequestMessage(HttpMethod.Get, new Uri("/?q=x", UriKind.Relative));
        htmxRequest.Headers.Add("HX-Request", "true");
        using var htmx = await client.SendAsync(htmxRequest, Ct);

        home.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        home.Headers.Location!.PathAndQuery.ShouldBe("/login?ReturnUrl=%2F");
        newRecipe.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        htmx.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        htmx.Headers.GetValues("HX-Redirect").ShouldBe(["/login"]);
    }

    [Fact]
    public async Task HealthStaticFilesAndLoginPageAreAnonymous()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var health = await GetAsync(client, "/health");
        using var css = await GetAsync(client, "/css/site.css");
        using var js = await GetAsync(client, "/js/site.js");
        using var login = await GetAsync(client, "/login?returnUrl=%2Fpaste");
        var loginHtml = await login.Content.ReadAsStringAsync(Ct);

        health.StatusCode.ShouldBe(HttpStatusCode.OK);
        css.StatusCode.ShouldBe(HttpStatusCode.OK);
        js.StatusCode.ShouldBe(HttpStatusCode.OK);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        loginHtml.ShouldContain("name=\"username\"");
        loginHtml.ShouldContain("type=\"password\"");
        loginHtml.ShouldContain("name=\"returnUrl\" value=\"/paste\"");
        loginHtml.ShouldNotContain("href=\"/paste\"");
        loginHtml.ShouldNotContain("Изход");
    }

    [Theory]
    [InlineData("intruder", TestOwner.Password)]
    [InlineData(TestOwner.Username, "wrong password here")]
    [InlineData(TestOwner.Username, "")]
    [InlineData("", TestOwner.Password)]
    [InlineData("", "")]
    public async Task FailedSignInIs401WithOneMessageAndNoCookie(string username, string password)
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var response = await LoginAsync(client, username, password);
        var html = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        html.ShouldContain(WrongCredentials);
        if (username.Length > 0)
        {
            html.ShouldContain($"name=\"username\" value=\"{username}\"");
        }

        if (password.Length > 0)
        {
            html.ShouldNotContain(password);
        }

        AuthCookie(response).ShouldBeNull();
        using var home = await GetAsync(client, "/");
        home.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("OWNER")]
    [InlineData("  Owner ")]
    public async Task UsernameMatchesCaseInsensitivelyAndTrimmed(string username)
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var response = await LoginAsync(client, username);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        AuthCookie(response).ShouldNotBeNull();
    }

    [Fact]
    public async Task CorrectCredentialsSetCookieAndRedirectToLocalReturnUrl()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var response = await LoginAsync(client, returnUrl: "/paste");

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe("/paste");
        var cookie = AuthCookie(response).ShouldNotBeNull();
        cookie.ShouldContain("httponly", Case.Insensitive);
        cookie.ShouldContain("samesite=lax", Case.Insensitive);
        cookie.ShouldContain("expires=", Case.Insensitive);
        cookie.ShouldNotContain("secure", Case.Insensitive);
        using var home = await GetAsync(client, "/");
        home.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await home.Content.ReadAsStringAsync(Ct)).ShouldContain("Изход");
    }

    [Theory]
    [InlineData("https://evil.example/")]
    [InlineData("//evil.example/")]
    [InlineData("/\\evil.example/")]
    [InlineData("")]
    public async Task NonLocalReturnUrlRedirectsHome(string returnUrl)
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var response = await LoginAsync(client, returnUrl: returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location!.OriginalString.ShouldBe("/");
    }

    [Fact]
    public async Task SixthLoginWithinAMinuteIs429()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        for (var i = 0; i < 5; i++)
        {
            using var attempt = await LoginAsync(client, password: "wrong");
            attempt.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var sixth = await LoginAsync(client);

        sixth.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await sixth.Content.ReadAsStringAsync(Ct)).ShouldContain("Твърде много опити. Опитайте отново след минута.");
        AuthCookie(sixth).ShouldBeNull();
    }

    [Fact]
    public async Task ForwardedHttpsGivesSecureCookie()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        using var response = await LoginAsync(client);

        AuthCookie(response).ShouldNotBeNull().ShouldContain("secure", Case.Insensitive);
    }

    [Fact]
    public async Task LogoutEndsTheSession()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);
        using var login = await LoginAsync(client);

        using var logout = await Forms.PostAsync(client, "/logout", []);
        using var home = await GetAsync(client, "/");

        logout.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        logout.Headers.Location!.OriginalString.ShouldBe("/login");
        home.StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Theory]
    [InlineData(TestOwner.Username, TestOwner.Password, HttpStatusCode.OK)] // control: same owner (new salt) keeps the session
    [InlineData(TestOwner.Username, "a brand new password", HttpStatusCode.Redirect)]
    [InlineData("someone-else", TestOwner.Password, HttpStatusCode.Redirect)]
    public async Task ChangingCredentialsInvalidatesExistingSessions(string username, string password, HttpStatusCode expected)
    {
        var keys = Directory.CreateTempSubdirectory("cookbook-dp-");
        try
        {
            void SharedKeys(IServiceCollection services) =>
                services.AddDataProtection().PersistKeysToFileSystem(keys).SetApplicationName("cookbook-tests");

            var original = TestOwner.Settings();
            string cookie;
            await using (var factory = new CookbookWebFactory(SharedKeys, original))
            {
                using var client = factory.CreateClient(NoRedirects);
                using var login = await LoginAsync(client);
                cookie = AuthCookie(login).ShouldNotBeNull().Split(';')[0];
            }

            var changed = username == TestOwner.Username && password == TestOwner.Password
                ? original
                : TestOwner.Settings(username, password);
            await using var restarted = new CookbookWebFactory(SharedKeys, changed);
            using var raw = restarted.Server.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
            request.Headers.Add("Cookie", cookie);
            using var response = await raw.SendAsync(request, Ct);

            response.StatusCode.ShouldBe(expected);
        }
        finally
        {
            keys.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task LoginWithoutAntiforgeryTokenIs400()
    {
        await using var factory = Secured();
        using var client = factory.CreateClient(NoRedirects);

        using var response = await Forms.PostAsync(
            client, "/login", [new("username", TestOwner.Username), new("password", TestOwner.Password)], antiforgery: false);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        AuthCookie(response).ShouldBeNull();
    }

    [Fact]
    public async Task FailedSignInsAreLoggedWithSanitizedUsernameAndNoPassword()
    {
        var logs = new CapturingLoggerProvider();
        await using var factory = Secured(services => services.AddSingleton<ILoggerProvider>(logs));
        using var client = factory.CreateClient(NoRedirects);

        using var wrong = await LoginAsync(client, password: "wrong password here");
        using var injected = await LoginAsync(client, "evil\r\nInformation fake entry", "x");
        using var longName = await LoginAsync(client, new string('a', 100), "x");

        var failures = logs.Messages.Where(m => m.StartsWith("Warning", StringComparison.Ordinal) && m.Contains("Failed sign-in for user")).ToList();
        failures.Count.ShouldBe(3);
        failures[0].ShouldContain("Failed sign-in for user owner");
        failures[1].ShouldNotContain("\n");
        failures[1].ShouldContain("evil??Information fake entry");
        failures[2].ShouldContain("Failed sign-in for user " + new string('a', 64) + " ");
        failures[2].ShouldNotContain(new string('a', 65));
        logs.Messages.ShouldAllBe(m => !m.Contains("wrong password here"));
    }

    [Fact]
    public async Task PasswordAndHashAreNeverLogged()
    {
        var logs = new CapturingLoggerProvider();
        var settings = TestOwner.Settings();
        await using var factory = new CookbookWebFactory(services => services.AddSingleton<ILoggerProvider>(logs), settings);
        using var client = factory.CreateClient(NoRedirects);

        using var wrong = await LoginAsync(client, password: "wrong");
        using var right = await LoginAsync(client);
        using var home = await GetAsync(client, "/");

        home.StatusCode.ShouldBe(HttpStatusCode.OK);
        logs.Messages.ShouldNotBeEmpty();
        logs.Messages.ShouldAllBe(m => !m.Contains(TestOwner.Password) && !m.Contains(settings["Auth:PasswordHash"]));
    }

    [Fact]
    public async Task DisabledAuthLogsAStartupWarning()
    {
        var logs = new CapturingLoggerProvider();
        await using var factory = new CookbookWebFactory(services => services.AddSingleton<ILoggerProvider>(logs));
        using var client = factory.CreateClient();

        logs.Messages.ShouldContain(m => m.StartsWith("Warning", StringComparison.Ordinal)
            && m.Contains("Authentication is disabled: set Auth:Username and Auth:PasswordHash before exposing the app."));
    }

    public static TheoryData<string, string?, string?, string?> Misconfigurations => new()
    {
        { "username without hash", TestOwner.Username, null, null },
        { "hash without username", null, TestOwner.Hash(TestOwner.Password), null },
        { "invalid hash", TestOwner.Username, "not-a-hash", null },
        { "v2 hash", TestOwner.Username, Convert.ToBase64String(new byte[49]), null },
        { "required but off", null, null, "true" },
    };

    [Theory]
    [MemberData(nameof(Misconfigurations))]
    public async Task StartupFailsOnMisconfiguration(string because, string? username, string? hash, string? required)
    {
        var settings = new Dictionary<string, string>();
        if (username is not null)
        {
            settings["Auth:Username"] = username;
        }

        if (hash is not null)
        {
            settings["Auth:PasswordHash"] = hash;
        }

        if (required is not null)
        {
            settings["Auth:Required"] = required;
        }

        await using var factory = new CookbookWebFactory(settings: settings);

        var error = Should.Throw<Exception>(() => factory.CreateClient(), because);
        error.ToString().ShouldContain("Auth:");
    }

    [Fact]
    public async Task RequiredWithCredentialsStarts()
    {
        var settings = TestOwner.Settings();
        settings["Auth:Required"] = "true";
        await using var factory = new CookbookWebFactory(settings: settings);
        using var client = factory.CreateClient(NoRedirects);

        using var health = await GetAsync(client, "/health");

        health.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
