namespace Cookbook.Tests.Infrastructure;

internal static class TestPaths
{
    public static string SolutionRoot { get; } = FindSolutionRoot();

    private static string FindSolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Cookbook.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Cookbook.slnx not found.");
    }
}
