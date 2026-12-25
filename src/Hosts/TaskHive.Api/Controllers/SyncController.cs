using Mediator;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Sync;

namespace TaskHive.Api.Controllers;

[Route("api/v1/spaces/{spaceId:guid}/sync")]
[TypeFilter<SpaceMembershipFilter>(Order = 0)]
[TypeFilter<SyncProtocolFilter>(Order = 1)]
public sealed class SyncController(ISender sender) : ApiControllerBase
{
    [HttpGet("pull")]
    public async Task<ActionResult<SyncPage>> PullAsync(string? cursor, Guid? projectId, CancellationToken cancellationToken) =>
        ToActionResult(await sender.Send(new PullChangesQuery(cursor, projectId), cancellationToken));

    [HttpPost("push")]
    public async Task<PushResult> PushAsync(PushChangesCommand command, CancellationToken cancellationToken) =>
        await sender.Send(command, cancellationToken);
}
