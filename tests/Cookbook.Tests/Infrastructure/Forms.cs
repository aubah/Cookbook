using System.Text.RegularExpressions;
using Cookbook.Core.Editing;

namespace Cookbook.Tests.Infrastructure;

/// <summary>Posts forms the way the browser does: antiforgery token from the layout meta tag plus the cookie.</summary>
internal static partial class Forms
{
    public static async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string page = "/")
    {
        var html = await client.GetStringAsync(new Uri(page, UriKind.Relative), TestContext.Current.CancellationToken);
        return AntiforgeryMeta().Match(html) is { Success: true } m
            ? m.Groups[1].Value
            : throw new InvalidOperationException("antiforgery-token meta tag not found");
    }

    public static async Task<HttpResponseMessage> PostAsync(
        HttpClient client, string path, IEnumerable<KeyValuePair<string, string>> fields, bool antiforgery = true, string tokenPage = "/")
    {
        var all = fields.ToList();
        if (antiforgery)
        {
            all.Add(new("__RequestVerificationToken", await GetAntiforgeryTokenAsync(client, tokenPage)));
        }

        using var content = new FormUrlEncodedContent(all);
        return await client.PostAsync(new Uri(path, UriKind.Relative), content, TestContext.Current.CancellationToken);
    }

    /// <summary>The editor's field names (SPEC §6.4): list rows keyed by <c>X.Index</c>.</summary>
    public static List<KeyValuePair<string, string>> RecipeFields(RecipeDraft draft)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("Title", draft.Title ?? string.Empty),
            new("Description", draft.Description ?? string.Empty),
            new("Servings", draft.Servings ?? string.Empty),
            new("PrepMinutes", draft.PrepMinutes ?? string.Empty),
            new("CookMinutes", draft.CookMinutes ?? string.Empty),
            new("TotalMinutes", draft.TotalMinutes ?? string.Empty),
            new("Tags", draft.Tags ?? string.Empty),
            new("Notes", draft.Notes ?? string.Empty),
        };
        foreach (var row in draft.Ingredients)
        {
            var p = $"Ingredients[{row.Key}]";
            fields.Add(new("Ingredients.Index", row.Key!));
            fields.Add(new($"{p}.Key", row.Key!));
            fields.Add(new($"{p}.Group", row.Group ?? string.Empty));
            fields.Add(new($"{p}.Quantity", row.Quantity ?? string.Empty));
            fields.Add(new($"{p}.Unit", row.Unit ?? string.Empty));
            fields.Add(new($"{p}.Name", row.Name ?? string.Empty));
            fields.Add(new($"{p}.Note", row.Note ?? string.Empty));
        }

        foreach (var row in draft.Steps)
        {
            var p = $"Steps[{row.Key}]";
            fields.Add(new("Steps.Index", row.Key!));
            fields.Add(new($"{p}.Key", row.Key!));
            fields.Add(new($"{p}.Section", row.Section ?? string.Empty));
            fields.Add(new($"{p}.Text", row.Text ?? string.Empty));
        }

        return fields;
    }

    [GeneratedRegex(""""name="antiforgery-token" content="([^"]+)"""")]
    private static partial Regex AntiforgeryMeta();
}
