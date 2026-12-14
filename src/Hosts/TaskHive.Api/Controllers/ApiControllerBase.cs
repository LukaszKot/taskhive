using System.Security.Claims;

using Microsoft.AspNetCore.Mvc;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected internal string UserId => User.FindFirstValue("oid")!;

    protected internal string? UserName => User.FindFirstValue("name");

    protected internal string? UserEmail => User.FindFirstValue("email");

    protected ActionResult<T> ToActionResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            return result.Value;
        }

        var error = result.Error!;

        return Problem(statusCode: StatusCodeFor(error.Type), title: error.Description);
    }

    private static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
