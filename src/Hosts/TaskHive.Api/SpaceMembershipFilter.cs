using System.Security.Claims;

using TaskHive.SharedKernel;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Api;

internal sealed class SpaceMembershipFilter(ISpaces spaces, SpaceContext spaceContext) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.GetRouteValue("spaceId")?.ToString(), out var spaceId)
            || await spaces.FindMySpaceAsync(http.User.FindFirstValue("oid")!, spaceId, http.RequestAborted) is null)
        {
            return Results.NotFound();
        }

        spaceContext.Enter(spaceId);

        return await next(context);
    }
}
