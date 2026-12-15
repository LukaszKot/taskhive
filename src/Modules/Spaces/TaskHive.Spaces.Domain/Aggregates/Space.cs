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

    public static Result<Space> Create(string name, string? emoji, SpaceColour colour, UserProfile owner, DateTimeOffset now)
    {
        var space = new Space { Id = new SpaceId(Guid.CreateVersion7(now)), CreatedAt = now };
        var settings = space.ChangeSettings(name, emoji, colour);
        if (!settings.IsSuccess)
        {
            return settings;
        }

        space._memberships.Add(new SpaceMembership(space.Id, owner.Id, SpaceRole.Owner));

        return space;
    }

    public static Space CreatePersonal(UserProfile owner, DateTimeOffset now) =>
        Create(PersonalName, null, SpaceColour.Blue, owner, now).Value;

    public Result<Space> ChangeSettings(string name, string? emoji, SpaceColour colour)
    {
        var trimmedName = name.Trim();
        if (trimmedName.Length is 0 or > MaxNameLength)
        {
            return Error.Validation($"A space name must be 1 to {MaxNameLength} characters.");
        }

        var normalizedEmoji = string.IsNullOrWhiteSpace(emoji) ? null : emoji.Trim();
        if (normalizedEmoji is not null && !IsOneEmoji(normalizedEmoji))
        {
            return Error.Validation("A space avatar must be a single emoji.");
        }

        if (!Enum.IsDefined(colour))
        {
            return Error.Validation($"{colour} is not a space colour.");
        }

        Name = trimmedName;
        Emoji = normalizedEmoji;
        Colour = colour;

        return this;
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

    private static bool IsOneEmoji(string value) =>
        value.Length <= MaxEmojiLength
        && new StringInfo(value).LengthInTextElements == 1
        && Rune.GetUnicodeCategory(Rune.GetRuneAt(value, 0)) == UnicodeCategory.OtherSymbol;
}
