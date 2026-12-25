using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record TaskName
{
    public const int MaxLength = 255;

    private TaskName(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<TaskName> Create(string? value) => Error.Validation("Not implemented.");

    public override string ToString() => Value;
}
