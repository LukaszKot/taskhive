using TaskHive.SharedKernel.Results;

namespace TaskHive.SharedKernel.ValueObjects;

public sealed record Colour
{
    public const int MaxLength = 16;

    public static readonly Colour Red = new("Red");

    public static readonly Colour Orange = new("Orange");

    public static readonly Colour Yellow = new("Yellow");

    public static readonly Colour Green = new("Green");

    public static readonly Colour Teal = new("Teal");

    public static readonly Colour Blue = new("Blue");

    public static readonly Colour Purple = new("Purple");

    public static readonly Colour Pink = new("Pink");

    public static readonly Colour Grey = new("Grey");

    private static readonly Colour[] Palette = [Red, Orange, Yellow, Green, Teal, Blue, Purple, Pink, Grey];

    private Colour(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<Colour> Create(string? value)
    {
        if (value is null)
        {
            return Blue;
        }

        var colour = Palette.SingleOrDefault(c => c.Value == value);

        return colour is null ? Error.Validation($"{value} is not a colour.") : colour;
    }

    public override string ToString() => Value;
}
