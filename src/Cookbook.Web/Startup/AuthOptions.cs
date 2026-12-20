using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Cookbook.Web.Startup;

/// <summary>SPEC §6.8: the single owner. Both <see cref="Username"/> and <see cref="PasswordHash"/> blank = off.</summary>
public sealed class AuthOptions
{
    public const string Section = "Auth";

    public string? Username { get; set; }

    /// <summary>An ASP.NET Core Identity <see cref="PasswordHasher{TUser}"/> (v3, PBKDF2) hash; see §6.9.</summary>
    public string? PasswordHash { get; set; }

    /// <summary>When true, startup fails while authentication is off (Docker sets it).</summary>
    public bool Required { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(PasswordHash);

    /// <summary>
    /// Checks both fields without revealing which one is wrong: the username comparison is fixed-time and the
    /// password hash is verified even when the username does not match.
    /// </summary>
    public bool Verify(string? username, string? password)
    {
        if (!Enabled)
        {
            return false;
        }

        var usernameMatches = CryptographicOperations.FixedTimeEquals(KeyOf(username), KeyOf(Username));
        var passwordMatches = OwnerPasswords.Verify(PasswordHash!, password ?? string.Empty);
        return usernameMatches & passwordMatches;
    }

    /// <summary>
    /// Stored in the (encrypted) sign-in cookie and re-checked on every request: changing the username or the
    /// password hash signs out every existing session.
    /// </summary>
    public string Fingerprint() =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes($"cookbook-session:{Normalize(Username)}\n{PasswordHash}")));

    private static string Normalize(string? username) => (username ?? string.Empty).Trim().ToUpperInvariant();

    private static byte[] KeyOf(string? username) => SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(username)));
}

/// <summary>Identity's password hasher, used for both <c>hash-password</c> and sign-in.</summary>
internal static class OwnerPasswords
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Owner = new();

    public static string Hash(string password) => Hasher.HashPassword(Owner, password);

    public static bool Verify(string hash, string password) =>
        Hasher.VerifyHashedPassword(Owner, hash, password) != PasswordVerificationResult.Failed;

    /// <summary>Only the v3 format (marker byte 0x01) that <see cref="Hash"/> produces is accepted.</summary>
    public static bool IsValidHash(string hash)
    {
        var bytes = new byte[hash.Length];
        return Convert.TryFromBase64String(hash.Trim(), bytes, out var length) && length > 13 && bytes[0] == 0x01;
    }
}

/// <summary>SPEC §6.8: misconfiguration fails fast at startup.</summary>
internal sealed class AuthOptionsValidator : IValidateOptions<AuthOptions>
{
    public ValidateOptionsResult Validate(string? name, AuthOptions options)
    {
        var hasUser = !string.IsNullOrWhiteSpace(options.Username);
        var hasHash = !string.IsNullOrWhiteSpace(options.PasswordHash);
        if (hasUser && !hasHash)
        {
            return ValidateOptionsResult.Fail("Auth:Username is set but Auth:PasswordHash is missing. Generate one with 'hash-password'.");
        }

        if (hasHash && !hasUser)
        {
            return ValidateOptionsResult.Fail("Auth:PasswordHash is set but Auth:Username is missing.");
        }

        if (hasHash && !OwnerPasswords.IsValidHash(options.PasswordHash!))
        {
            return ValidateOptionsResult.Fail("Auth:PasswordHash is not a valid hash. Generate one with 'hash-password'.");
        }

        if (options.Required && !options.Enabled)
        {
            return ValidateOptionsResult.Fail("Auth:Required is true but Auth:Username and Auth:PasswordHash are not set.");
        }

        return ValidateOptionsResult.Success;
    }
}
