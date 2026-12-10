using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[ApiController]
[Route("api/v1/spaces/{spaceId:guid}")]
[TypeFilter<SpaceMembershipFilter>]
public sealed class SpacesController(ISpaces spaces) : ControllerBase
{
    [HttpGet]
    public async Task<MySpace?> GetAsync(Guid spaceId, CancellationToken cancellationToken) =>
        await spaces.FindMySpaceAsync(User.FindFirstValue("oid")!, spaceId, cancellationToken);
}
