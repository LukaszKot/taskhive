using Mediator;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[Route("api/v1/spaces")]
public sealed class MySpacesController(ISender sender) : ApiControllerBase
{
    [HttpPost]
    public async Task<ActionResult<MySpace>> CreateAsync(SpaceSettings settings, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CreateSpaceCommand(UserId, settings.Name, settings.Emoji, settings.Colour),
            cancellationToken);

        return result.IsSuccess ? Created($"/api/v1/spaces/{result.Value.Id}", result.Value) : ToActionResult(result);
    }
}
