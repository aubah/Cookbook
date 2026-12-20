using Microsoft.AspNetCore.Mvc;

namespace Cookbook.Web;

internal static class Redirects
{
    /// <summary>303 See Other (PRG, SPEC §6.1).</summary>
    public static StatusCodeResult SeeOther(this ControllerBase controller, string location)
    {
        controller.Response.Headers.Location = location;
        return controller.StatusCode(StatusCodes.Status303SeeOther);
    }
}
