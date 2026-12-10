using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

using TaskHive.Spaces.Contracts;

namespace TaskHive.Api.Controllers;

[ApiController]
[Route("api/v1/me")]
public sealed class MeController(ISpaces spaces) : ControllerBase
{
    [HttpGet]
    public async Task<Me> GetAsync(CancellationToken cancellationToken)
    {
        var oid = User.FindFirstValue("oid")!;

        return new Me(
            oid,
            User.FindFirstValue("name"),
            User.FindFirstValue("email"),
            await spaces.GetMySpacesAsync(oid, cancellationToken));
    }

    [HttpPost]
    public async Task<Me> OnboardAsync(CancellationToken cancellationToken)
    {
        await spaces.OnboardAsync(
            User.FindFirstValue("oid")!, User.FindFirstValue("name"), User.FindFirstValue("email"), cancellationToken);

        return await GetAsync(cancellationToken);
    }
}

public sealed record Me(string Id, string? Name, string? Email, IReadOnlyList<MySpace> Spaces);
