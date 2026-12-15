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

    public static Result<Space> Create(string name, string? emoji, SpaceColour colour, UserProfile owner, DateTimeOffset now) =>
        throw new NotImplementedException();

    public static Space CreatePersonal(UserProfile owner, DateTimeOffset now)
    {
        var space = new Space { Id = new SpaceId(Guid.CreateVersion7(now)), Name = PersonalName, CreatedAt = now };
        space._memberships.Add(new SpaceMembership(space.Id, owner.Id, SpaceRole.Owner));

        return space;
    }

    public Result<Space> ChangeSettings(string name, string? emoji, SpaceColour colour) =>
        throw new NotImplementedException();

    public Result<Space> Leave(UserProfileId member) =>
        throw new NotImplementedException();
}
