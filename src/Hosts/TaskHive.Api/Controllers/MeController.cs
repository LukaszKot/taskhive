using Mediator;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[Route("api/v1/me")]
public sealed class MeController(ISender sender) : ApiControllerBase
{
    [HttpGet]
    public async Task<Me> GetAsync(CancellationToken cancellationToken) =>
        new(UserId, UserName, UserEmail, await sender.Send(new GetMySpacesQuery(UserId), cancellationToken));

    [HttpPost]
    public async Task<Me> OnboardAsync(CancellationToken cancellationToken)
    {
        await sender.Send(new OnboardCommand(UserId, UserName, UserEmail), cancellationToken);

        return await GetAsync(cancellationToken);
    }
}

public sealed record Me(string Id, string? Name, string? Email, IReadOnlyList<MySpace> Spaces);
