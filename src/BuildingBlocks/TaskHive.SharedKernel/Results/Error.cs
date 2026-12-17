namespace TaskHive.SharedKernel.Results;

public sealed record Error(ErrorType Type, string Description)
{
    public static Error NotFound(string description) => new(ErrorType.NotFound, description);

    public static Error Validation(string description) => new(ErrorType.Validation, description);

    public static Error Forbidden(string description) => new(ErrorType.Forbidden, description);

    public static Error Conflict(string description) => new(ErrorType.Conflict, description);
}
