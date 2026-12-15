using System.Security.Claims;

using Mediator;

using Microsoft.AspNetCore.Mvc;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Api.Controllers;

[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected internal string UserId => User.FindFirstValue("oid")!;

    protected internal string? UserName => User.FindFirstValue("name");

    protected internal string? UserEmail => User.FindFirstValue("email");

    protected ActionResult<T> ToActionResult<T>(Result<T> result) =>
        result.IsSuccess ? result.Value : ProblemFor(result.Error!);

    protected IActionResult ToNoContentResult(Result<Unit> result) =>
        result.IsSuccess ? NoContent() : ProblemFor(result.Error!);

    private ObjectResult ProblemFor(Error error) => Problem(statusCode: StatusCodeFor(error.Type), title: error.Description);

    private static int StatusCodeFor(ErrorType type) => type switch
    {
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
