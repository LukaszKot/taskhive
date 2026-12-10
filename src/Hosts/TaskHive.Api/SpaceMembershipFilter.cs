using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Api;

internal sealed class SpaceMembershipFilter(ISpaces spaces, SpaceContext spaceContext) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(context.RouteData.Values["spaceId"]?.ToString(), out var spaceId)
            || await spaces.FindMySpaceAsync(http.User.FindFirstValue("oid")!, spaceId, http.RequestAborted) is null)
        {
            context.Result = new NotFoundResult();
            return;
        }

        spaceContext.Enter(new SpaceId(spaceId));

        await next();
    }
}
