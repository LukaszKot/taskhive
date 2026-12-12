using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

namespace TaskHive.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected internal string UserId => User.FindFirstValue("oid")!;

    protected internal string? UserName => User.FindFirstValue("name");

    protected internal string? UserEmail => User.FindFirstValue("email");
}
