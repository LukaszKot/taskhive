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

    [HttpGet("members")]
    public async Task<IReadOnlyList<SpaceMember>> GetMembersAsync(Guid spaceId, CancellationToken cancellationToken) =>
        await sender.Send(new GetSpaceMembersQuery(UserId, spaceId), cancellationToken);

    [HttpPut("members/{memberId:guid}")]
    public async Task<IActionResult> ChangeRoleAsync(
        Guid spaceId,
        Guid memberId,
        MemberRole memberRole,
        CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(
            new ChangeMemberRoleCommand(UserId, spaceId, memberId, memberRole.Role),
            cancellationToken));

    [HttpDelete("members/{memberId:guid}")]
    public async Task<IActionResult> RemoveMemberAsync(Guid spaceId, Guid memberId, CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(new RemoveMemberCommand(UserId, spaceId, memberId), cancellationToken));

    [HttpDelete("members/me")]
    public async Task<IActionResult> LeaveAsync(Guid spaceId, Guid? successorId, CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(new LeaveSpaceCommand(UserId, spaceId, successorId), cancellationToken));

    [HttpDelete]
    public async Task<IActionResult> DeleteAsync(Guid spaceId, CancellationToken cancellationToken) =>
        ToNoContentResult(await sender.Send(new DeleteSpaceCommand(UserId, spaceId), cancellationToken));
}

public sealed record SpaceSettings(string Name, string? Emoji, string? Colour);

public sealed record MemberRole(string Role);
