using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Cookbook.Web.Health;

/// <summary>Writes <c>{"status":"Healthy"}</c> / <c>{"status":"Unhealthy"}</c> (SPEC §6.2).</summary>
internal static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return JsonSerializer.SerializeAsync(
            context.Response.Body,
            new { status = report.Status.ToString() },
            cancellationToken: context.RequestAborted);
    }
}
