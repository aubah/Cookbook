using System.Xml.Linq;
using Cookbook.Core.Recipes;
using Cookbook.Tests.Infrastructure;

namespace Cookbook.Tests.Architecture;

public sealed class CoreBoundaryTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "Cookbook.",
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "System.Net.Http",
    ];

    [Fact(DisplayName = "Core_HasNoForbiddenReferences")]
    public void CoreHasNoForbiddenReferences()
    {
        var references = typeof(Recipe).Assembly.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        references.ShouldNotBeEmpty();
        references.Where(name => ForbiddenPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal)))
            .ShouldBeEmpty();

        var csproj = XDocument.Load(Path.Combine(TestPaths.SolutionRoot, "src", "Cookbook.Core", "Cookbook.Core.csproj"));
        csproj.Descendants().Select(e => e.Name.LocalName)
            .ShouldNotContain(n => n == "PackageReference" || n == "ProjectReference");
    }
}
