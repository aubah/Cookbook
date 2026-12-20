using Microsoft.AspNetCore.Identity;

namespace Cookbook.Tests.Infrastructure;

/// <summary>Owner credentials for auth-enabled factories (SPEC §6.8). Hashes are made with Identity's hasher.</summary>
internal static class TestOwner
{
    public const string Username = "owner";
    public const string Password = "correct horse battery";

    public static string Hash(string password) => new PasswordHasher<object>().HashPassword(new object(), password);

    public static Dictionary<string, string> Settings(string username = Username, string password = Password) => new()
    {
        ["Auth:Username"] = username,
        ["Auth:PasswordHash"] = Hash(password),
    };
}
