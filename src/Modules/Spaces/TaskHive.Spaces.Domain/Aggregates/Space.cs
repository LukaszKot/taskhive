using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.Entities;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Domain.Aggregates;

public sealed class Space
{
    public const string PersonalName = "Personal";

    private readonly List<SpaceMembership> _memberships = [];

    private Space()
    {
    }

    public SpaceId Id { get; private set; }

    public SpaceName Name { get; private set; } = null!;

    public SpaceEmoji? Emoji { get; private set; }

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
        var parsedName = SpaceName.Create(name);
        var parsedEmoji = string.IsNullOrWhiteSpace(emoji) ? null : SpaceEmoji.Create(emoji);
        var parsedColour = ParseColour(colour);

        return Result.Combine(parsedName, parsedEmoji ?? Result.Success(), parsedColour)
            .OnSuccess(() =>
            {
                Name = parsedName.Value;
                Emoji = parsedEmoji?.Value;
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
}
