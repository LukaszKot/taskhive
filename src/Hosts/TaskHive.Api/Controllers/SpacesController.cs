using Mediator;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[Route("api/v1/spaces/{spaceId:guid}")]
[TypeFilter<SpaceMembershipFilter>]
public sealed class SpacesController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    public async Task<ActionResult<MySpace>> GetAsync(Guid spaceId, CancellationToken cancellationToken) =>
        ToActionResult(await sender.Send(new FindMySpaceQuery(UserId, spaceId), cancellationToken));

    [HttpPut]
    public async Task<ActionResult<MySpace>> UpdateAsync(Guid spaceId, SpaceSettings settings, CancellationToken cancellationToken) =>
        ToActionResult(await sender.Send(
            new UpdateSpaceCommand(UserId, spaceId, settings.Name, settings.Emoji, settings.Colour),
            cancellationToken));

    [HttpDelete("members/me")]
    public async Task<IActionResult> LeaveAsync(Guid spaceId, CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(new LeaveSpaceCommand(UserId, spaceId), cancellationToken));

    [HttpDelete]
    public async Task<IActionResult> DeleteAsync(Guid spaceId, CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(new DeleteSpaceCommand(UserId, spaceId), cancellationToken));
}

public sealed record SpaceSettings(string Name, string? Emoji, string? Colour);
