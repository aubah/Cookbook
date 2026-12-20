using System.Diagnostics;
using Cookbook.Web.Startup;
using Microsoft.AspNetCore.Identity;

namespace Cookbook.Tests.Web;

/// <summary>SPEC §6.9: <c>hash-password</c>.</summary>
public sealed class HashPasswordCommandTests
{
    private static (int Exit, string Out, string Err) Run(bool confirm, params string?[] inputs)
    {
        var queue = new Queue<string?>(inputs);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = HashPasswordCommand.Run(_ => queue.Count > 0 ? queue.Dequeue() : null, confirm, output, error);
        return (exit, output.ToString(), error.ToString());
    }

    private static bool Verifies(string hash, string password) =>
        new PasswordHasher<object>().VerifyHashedPassword(new object(), hash, password) != PasswordVerificationResult.Failed;

    [Fact]
    public void ValidPasswordPrintsAVerifiableHash()
    {
        var (exit, output, error) = Run(confirm: false, "correct horse battery");

        exit.ShouldBe(0);
        error.ShouldBeEmpty();
        var hash = output.Trim();
        hash.ShouldNotContain("correct horse battery");
        Verifies(hash, "correct horse battery").ShouldBeTrue();
        Verifies(hash, "correct horse batterY").ShouldBeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("eleven char")]
    public void ShortOrBlankPasswordExits1(string? password)
    {
        var (exit, output, error) = Run(confirm: false, password);

        exit.ShouldBe(1);
        output.ShouldBeEmpty();
        error.ShouldContain("12");
    }

    [Fact]
    public void InteractiveConfirmationMustMatch()
    {
        Run(confirm: true, "correct horse battery", "correct horse battery").Exit.ShouldBe(0);

        var (exit, output, error) = Run(confirm: true, "correct horse battery", "correct horse batterY");
        exit.ShouldBe(1);
        output.ShouldBeEmpty();
        error.ShouldContain("do not match");
    }

    [Fact]
    public async Task ProgramRunsOnlyTheCommandAndNeverStartsTheServer()
    {
        var workDir = Directory.CreateTempSubdirectory("cookbook-hash-");
        try
        {
            var start = new ProcessStartInfo("dotnet")
            {
                ArgumentList = { Path.Combine(AppContext.BaseDirectory, "Cookbook.Web.dll"), "hash-password" },
                WorkingDirectory = workDir.FullName,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.Environment["Urls"] = "http://127.0.0.1:0";
            using var process = Process.Start(start).ShouldNotBeNull();
            await process.StandardInput.WriteLineAsync("correct horse battery");
            process.StandardInput.Close();
            var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(timeout.Token);

            process.ExitCode.ShouldBe(0);
            Verifies(output.Trim(), "correct horse battery").ShouldBeTrue();
            Directory.Exists(Path.Combine(workDir.FullName, "data")).ShouldBeFalse("the server (and its database) must not start");
        }
        finally
        {
            workDir.Delete(recursive: true);
        }
    }
}
