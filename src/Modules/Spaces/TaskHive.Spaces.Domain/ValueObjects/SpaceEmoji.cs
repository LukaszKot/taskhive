using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Domain.ValueObjects;

public sealed record SpaceEmoji
{
    public const int MaxLength = 16;

    private SpaceEmoji(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<SpaceEmoji> Create(string value) => throw new NotImplementedException();

    public override string ToString() => Value;
}
