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

    public int MembershipVersion { get; private set; }

    public IReadOnlyCollection<SpaceMembership> Memberships => _memberships;

    public static Result<Space> Create(string name, string? emoji, string? colour, UserProfile owner, DateTimeOffset now)
    {
        var space = new Space { Id = new SpaceId(Guid.CreateVersion7(now)), CreatedAt = now };

        return space.ChangeSettings(name, emoji, colour)
            .OnSuccess(created => created._memberships.Add(new SpaceMembership(created.Id, owner.Id, SpaceRole.Owner, now)));
    }

    public static Space CreatePersonal(UserProfile owner, DateTimeOffset now) =>
        Create(PersonalName, null, null, owner, now).Value;

    public Result<Space> ChangeSettings(string name, string? emoji, string? colour)
    {
        var parsedName = SpaceName.Create(name);
        var parsedEmoji = SpaceEmoji.Create(emoji);
        var parsedColour = SpaceColour.Create(colour);

        return Result.Combine(parsedName, parsedEmoji, parsedColour)
            .OnSuccess(() =>
            {
                Name = parsedName.Value;
                Emoji = parsedEmoji.Value;
                Colour = parsedColour.Value;

                return this;
            });
    }

    public Result<Space> ChangeRole(UserProfileId actor, UserProfileId target, SpaceRole role) =>
        throw new NotImplementedException();

    public Result<Space> RemoveMember(UserProfileId actor, UserProfileId target) =>
        throw new NotImplementedException();

    public Result<Space> Leave(UserProfileId member, UserProfileId? successor = null) =>
        throw new NotImplementedException();

    internal void AddMember(UserProfileId member, SpaceRole role, DateTimeOffset joinedAt) =>
        _memberships.Add(new SpaceMembership(Id, member, role, joinedAt));
}
