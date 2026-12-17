using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Domain.ValueObjects;

public sealed record SpaceName
{
    public const int MaxLength = 100;

    private SpaceName(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<SpaceName> Create(string value)
    {
        var trimmed = value.Trim();

        return trimmed.Length is 0 or > MaxLength
            ? Error.Validation($"A space name must be 1 to {MaxLength} characters.")
            : new SpaceName(trimmed);
    }

    public override string ToString() => Value;
}
