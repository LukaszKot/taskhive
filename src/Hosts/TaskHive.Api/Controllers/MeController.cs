using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[Route("api/v1/me")]
public sealed class MeController(ISpaces spaces) : ApiControllerBase
{
    [HttpGet]
    public async Task<Me> GetAsync(CancellationToken cancellationToken) =>
        new(UserId, UserName, UserEmail, await spaces.GetMySpacesAsync(UserId, cancellationToken));

    [HttpPost]
    public async Task<Me> OnboardAsync(CancellationToken cancellationToken)
    {
        await spaces.OnboardAsync(UserId, UserName, UserEmail, cancellationToken);

        return await GetAsync(cancellationToken);
    }
}

public sealed record Me(string Id, string? Name, string? Email, IReadOnlyList<MySpace> Spaces);
