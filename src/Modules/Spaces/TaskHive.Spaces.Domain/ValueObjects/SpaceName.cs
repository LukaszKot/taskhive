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

    public static Result<SpaceName> Create(string value) => throw new NotImplementedException();

    public override string ToString() => Value;
}
