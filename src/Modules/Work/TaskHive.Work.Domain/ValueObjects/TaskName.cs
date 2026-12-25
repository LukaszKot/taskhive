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

    public static Result<TaskName> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;

        return trimmed.Length is 0 or > MaxLength
            ? Error.Validation($"A task name must be 1 to {MaxLength} characters.")
            : new TaskName(trimmed);
    }

    public override string ToString() => Value;
}
