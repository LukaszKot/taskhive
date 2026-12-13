namespace TaskHive.SharedKernel.Results;

public sealed record Error(ErrorType Type, string Description)
{
    public static Error NotFound(string description) => new(ErrorType.NotFound, description);
}
