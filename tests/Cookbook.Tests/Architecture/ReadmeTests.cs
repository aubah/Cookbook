using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Architecture;

public sealed class ReadmeTests
{
    [Theory]
    [InlineData("dotnet user-secrets")]
    [InlineData("Gemini:ApiKey")]
    [InlineData("aistudio.google.com")]
    [InlineData("Gemini:Model")]
    [InlineData("dotnet run --project src/Cookbook.Web")]
    [InlineData("http://0.0.0.0:5180")]
    [InlineData("anyone on your network")]
    [InlineData("dotnet build -warnaserror")]
    [InlineData("dotnet test")]
    [InlineData("data/cookbook.db")]
    [InlineData("Backup")]
    [InlineData("improve Google's products")]
    public void ReadmeCoversSetupRunAndData(string expected) =>
        File.ReadAllText(Path.Combine(TestPaths.SolutionRoot, "README.md")).ShouldContain(expected);
}
