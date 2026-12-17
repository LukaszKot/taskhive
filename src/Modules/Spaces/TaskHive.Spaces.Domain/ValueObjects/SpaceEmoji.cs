using System.Globalization;
using System.Text;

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

    public static Result<SpaceEmoji?> Create(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;

        return IsOneEmoji(trimmed) ? new SpaceEmoji(trimmed) : Error.Validation("A space avatar must be a single emoji.");
    }

    public override string ToString() => Value;

    private static bool IsOneEmoji(string value) =>
        value.Length is > 0 and <= MaxLength
        && new StringInfo(value).LengthInTextElements == 1
        && Rune.GetUnicodeCategory(Rune.GetRuneAt(value, 0)) == UnicodeCategory.OtherSymbol;
}
