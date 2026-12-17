using System.Globalization;
using System.Text;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.Entities;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Domain.Aggregates;

public sealed class Space
{
    public const string PersonalName = "Personal";

    public const int MaxNameLength = 100;

    public const int MaxEmojiLength = 16;

    private readonly List<SpaceMembership> _memberships = [];

    private Space()
    {
    }

    public SpaceId Id { get; private set; }

    public string Name { get; private set; } = null!;

    public string? Emoji { get; private set; }

    public SpaceColour Colour { get; private set; } = SpaceColour.Blue;

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<SpaceMembership> Memberships => _memberships;

    public static Result<Space> Create(string name, string? emoji, string? colour, UserProfile owner, DateTimeOffset now)
    {
        var space = new Space { Id = new SpaceId(Guid.CreateVersion7(now)), CreatedAt = now };

        return space.ChangeSettings(name, emoji, colour)
            .OnSuccess(created => created._memberships.Add(new SpaceMembership(created.Id, owner.Id, SpaceRole.Owner)));
    }

    public static Space CreatePersonal(UserProfile owner, DateTimeOffset now) =>
        Create(PersonalName, null, null, owner, now).Value;

    public Result<Space> ChangeSettings(string name, string? emoji, string? colour)
    {
        var trimmedName = name.Trim();
        var normalizedEmoji = string.IsNullOrWhiteSpace(emoji) ? null : emoji.Trim();
        var parsedColour = ParseColour(colour);

        return Result.Combine(ValidateName(trimmedName), ValidateEmoji(normalizedEmoji), parsedColour)
            .OnSuccess(() =>
            {
                Name = trimmedName;
                Emoji = normalizedEmoji;
                Colour = parsedColour.Value;

                return this;
            });
    }

    public Result<Space> Leave(UserProfileId member)
    {
        var membership = _memberships.SingleOrDefault(m => m.UserProfileId == member);
        if (membership is null)
        {
            return Error.NotFound("The user is not a member of this space.");
        }

        if (membership.Role == SpaceRole.Owner && _memberships.Count > 1)
        {
            return Error.Conflict("The owner must hand over ownership before leaving a space with other members.");
        }

        _memberships.Remove(membership);

        return this;
    }

    private static Result ValidateName(string name) =>
        name.Length is 0 or > MaxNameLength
            ? Error.Validation($"A space name must be 1 to {MaxNameLength} characters.")
            : Result.Success();

    private static Result ValidateEmoji(string? emoji) =>
        emoji is null || IsOneEmoji(emoji) ? Result.Success() : Error.Validation("A space avatar must be a single emoji.");

    private static Result<SpaceColour> ParseColour(string? colour)
    {
        if (colour is null)
        {
            return SpaceColour.Blue;
        }

        return Enum.GetNames<SpaceColour>().Contains(colour, StringComparer.Ordinal)
            ? Enum.Parse<SpaceColour>(colour)
            : Error.Validation($"{colour} is not a space colour.");
    }

    private static bool IsOneEmoji(string value) =>
        value.Length <= MaxEmojiLength
        && new StringInfo(value).LengthInTextElements == 1
        && Rune.GetUnicodeCategory(Rune.GetRuneAt(value, 0)) == UnicodeCategory.OtherSymbol;
}
