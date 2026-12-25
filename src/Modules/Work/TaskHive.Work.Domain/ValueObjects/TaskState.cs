using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record TaskState
{
    public const int MaxLength = 16;

    public static readonly TaskState Active = new("Active");

    public static readonly TaskState Completed = new("Completed");

    public static readonly TaskState Abandoned = new("Abandoned");

    private TaskState(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<TaskState> Create(string? value) => Error.Validation("Not implemented.");

    public override string ToString() => Value;
}
