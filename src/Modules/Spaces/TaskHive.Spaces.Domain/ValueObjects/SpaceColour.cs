using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Domain.ValueObjects;

public sealed record SpaceColour
{
    public const int MaxLength = 16;

    public static readonly SpaceColour Red = new("Red");

    public static readonly SpaceColour Orange = new("Orange");

    public static readonly SpaceColour Yellow = new("Yellow");

    public static readonly SpaceColour Green = new("Green");

    public static readonly SpaceColour Teal = new("Teal");

    public static readonly SpaceColour Blue = new("Blue");

    public static readonly SpaceColour Purple = new("Purple");

    public static readonly SpaceColour Pink = new("Pink");

    public static readonly SpaceColour Grey = new("Grey");

    private SpaceColour(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<SpaceColour> Create(string? value) => throw new NotImplementedException();

    public override string ToString() => Value;
}
