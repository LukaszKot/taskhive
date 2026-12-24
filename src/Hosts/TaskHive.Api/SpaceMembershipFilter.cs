using Mediator;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

using TaskHive.Api.Controllers;
using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Api;

internal sealed class SpaceMembershipFilter(ISender sender, SpaceContext spaceContext) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!Guid.TryParse(context.RouteData.Values["spaceId"]?.ToString(), out var spaceId))
        {
            context.Result = new NotFoundResult();
            return;
        }

        var controller = (ApiControllerBase)context.Controller;
        var space = await sender.Send(new FindMySpaceQuery(controller.UserId, spaceId), context.HttpContext.RequestAborted);
        if (!space.IsSuccess)
        {
            context.Result = new NotFoundResult();
            return;
        }

        spaceContext.Enter(new SpaceId(spaceId), new UserProfileId(space.Value.MemberId));

        await next();
    }
}
