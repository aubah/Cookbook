using System.Text;

namespace Cookbook.Web.Startup;

/// <summary>
/// SPEC §6.9: <c>Cookbook.Web hash-password</c> prints an <see cref="OwnerPasswords"/> hash for <c>Auth:PasswordHash</c>.
/// The password comes from standard input (masked and confirmed on a terminal), never from the command line.
/// </summary>
internal static class HashPasswordCommand
{
    public const string Name = "hash-password";
    public const int MinLength = 12;

    public static int RunOnConsole()
    {
        var interactive = !Console.IsInputRedirected;
        return Run(
            prompt =>
            {
                if (!interactive)
                {
                    return Console.In.ReadLine();
                }

                Console.Error.Write(prompt);
                return ReadMasked();
            },
            confirm: interactive,
            Console.Out,
            Console.Error);
    }

    public static int Run(Func<string, string?> read, bool confirm, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(read);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        var password = read("Password: ");
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinLength)
        {
            error.WriteLine($"The password must be at least {MinLength} characters.");
            return 1;
        }

        if (confirm && read("Repeat password: ") != password)
        {
            error.WriteLine("The passwords do not match.");
            return 1;
        }

        output.WriteLine(OwnerPasswords.Hash(password));
        return 0;
    }

    private static string ReadMasked()
    {
        var text = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return text.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (text.Length > 0)
                {
                    text.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }
    }
}
