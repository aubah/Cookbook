namespace Cookbook.Web;

internal static class Htmx
{
    public static bool IsHtmx(this HttpRequest request) =>
        string.Equals(request.Headers["HX-Request"], "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// An HTMX request that wants a partial. History-restore requests (cache miss on back/forward after
    /// <c>hx-push-url</c>) need the full page.
    /// </summary>
    public static bool WantsPartial(this HttpRequest request) =>
        request.IsHtmx()
        && !string.Equals(request.Headers["HX-History-Restore-Request"], "true", StringComparison.OrdinalIgnoreCase);
}
