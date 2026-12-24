using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record ProjectPurpose
{
    public const int MaxLength = 2000;

    private ProjectPurpose(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ProjectPurpose?> Create(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result<ProjectPurpose?>.Success(null);
        }

        var trimmed = value.Trim();

        return trimmed.Length > MaxLength
            ? Error.Validation($"A project purpose can have at most {MaxLength} characters.")
            : new ProjectPurpose(trimmed);
    }

    public override string ToString() => Value;
}
