using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record TaskState
{
    public const int MaxLength = 16;

    public static readonly TaskState Active = new("Active");

    public static readonly TaskState Completed = new("Completed");

    public static readonly TaskState Abandoned = new("Abandoned");

    private static readonly TaskState[] All = [Active, Completed, Abandoned];

    private TaskState(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<TaskState> Create(string? value)
    {
        var match = All.SingleOrDefault(candidate => candidate.Value == value);

        return match is null ? Error.Validation($"'{value}' is not a task status. Use Active, Completed or Abandoned.") : match;
    }

    public override string ToString() => Value;
}
