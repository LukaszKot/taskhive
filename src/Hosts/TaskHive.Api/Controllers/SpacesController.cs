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
}
