using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[Route("api/v1/spaces/{spaceId:guid}")]
[TypeFilter<SpaceMembershipFilter>]
public sealed class SpacesController(ISpaces spaces) : ApiControllerBase
{
    [HttpGet]
    public async Task<MySpace?> GetAsync(Guid spaceId, CancellationToken cancellationToken) =>
        await spaces.FindMySpaceAsync(UserId, spaceId, cancellationToken);
}
