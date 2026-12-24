using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record ProjectName
{
    public const int MaxLength = 100;

    private ProjectName(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ProjectName> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;

        return trimmed.Length is 0 or > MaxLength
            ? Error.Validation($"A project name must be 1 to {MaxLength} characters.")
            : new ProjectName(trimmed);
    }

    public override string ToString() => Value;
}
