using System.Globalization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using TaskHive.Sync;

namespace TaskHive.Api;

internal sealed class SyncProtocolFilter(SyncOptions options) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var header = context.HttpContext.Request.Headers[SyncOptions.ProtocolHeader].ToString();
        if (int.TryParse(header, NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            && options.ProtocolVersions.Contains(version))
        {
            return;
        }

        context.Result = ((ControllerBase)context.Controller).Problem(
            statusCode: StatusCodes.Status426UpgradeRequired,
            title: $"This sync protocol version is not supported. Send {SyncOptions.ProtocolHeader} with a supported version.");
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
