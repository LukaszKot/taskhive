using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.Entities;
using TaskHive.Spaces.Domain.Events;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Domain.Aggregates;

public sealed class Space : AggregateRoot
{
    public const string PersonalName = "Personal";

    private readonly List<SpaceMembership> _memberships = [];

    private Space()
    {
    }

    public SpaceId Id { get; private set; }

    public SpaceName Name { get; private set; } = null!;

    public SpaceEmoji? Emoji { get; private set; }

    public Colour Colour { get; private set; } = Colour.Blue;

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
        var parsedColour = Colour.Create(colour);

        return Result.Combine(parsedName, parsedEmoji, parsedColour)
            .OnSuccess(() =>
            {
                Name = parsedName.Value;
                Emoji = parsedEmoji.Value;
                Colour = parsedColour.Value;

                return this;
            });
    }

    public Result<Space> ChangeRole(UserProfileId actor, UserProfileId target, SpaceRole role)
    {
        var acting = MembershipOf(actor);
        var changed = MembershipOf(target);
        if (acting is null || changed is null)
        {
            return Error.NotFound("The user is not a member of this space.");
        }

        if (acting.Role == SpaceRole.Member)
        {
            return Error.Forbidden("Only the owner and admins can change roles.");
        }

        if (role == SpaceRole.Owner && acting.Role != SpaceRole.Owner)
        {
            return Error.Forbidden("Only the owner can hand over ownership.");
        }

        if (changed.Role == role)
        {
            return this;
        }

        if (changed.Role == SpaceRole.Owner)
        {
            return Error.Forbidden("The owner's role changes only when they hand over ownership.");
        }

        if (role == SpaceRole.Owner)
        {
            acting.ChangeRole(SpaceRole.Admin);
        }

        changed.ChangeRole(role);
        MembershipVersion++;

        return this;
    }

    public Result<Space> RemoveMember(UserProfileId actor, UserProfileId target)
    {
        if (actor == target)
        {
            return Error.Validation("Leave the space to remove yourself.");
        }

        var acting = MembershipOf(actor);
        var removed = MembershipOf(target);
        if (acting is null || removed is null)
        {
            return Error.NotFound("The user is not a member of this space.");
        }

        if (acting.Role == SpaceRole.Member)
        {
            return Error.Forbidden("Only the owner and admins can remove members.");
        }

        if (removed.Role == SpaceRole.Owner)
        {
            return Error.Forbidden("The owner can't be removed.");
        }

        _memberships.Remove(removed);
        MembershipVersion++;
        Raise(new MemberRemoved(Id, target));

        return this;
    }

    public Result<Space> Leave(UserProfileId member, UserProfileId? successor = null)
    {
        var leaving = MembershipOf(member);
        if (leaving is null)
        {
            return Error.NotFound("The user is not a member of this space.");
        }

        return Result.Success()
            .OnSuccessIf(
                leaving.Role == SpaceRole.Owner && _memberships.Count > 1,
                () => NextOwner(member, successor).OnSuccess(next => next.ChangeRole(SpaceRole.Owner)))
            .OnSuccess(() =>
            {
                _memberships.Remove(leaving);
                MembershipVersion++;
                Raise(new MemberLeft(Id, member));

                return this;
            });
    }

    internal void AddMember(UserProfileId member, SpaceRole role, DateTimeOffset joinedAt) =>
        _memberships.Add(new SpaceMembership(Id, member, role, joinedAt));

    private SpaceMembership? MembershipOf(UserProfileId member) =>
        _memberships.SingleOrDefault(m => m.UserProfileId == member);

    private Result<SpaceMembership> NextOwner(UserProfileId owner, UserProfileId? successor)
    {
        if (successor == owner)
        {
            return Error.Validation("Name another member as the next owner.");
        }

        if (successor is { } named)
        {
            return MembershipOf(named) is { } membership
                ? membership
                : Error.NotFound("The next owner must be a member of this space.");
        }

        return _memberships
            .Where(m => m.UserProfileId != owner)
            .OrderBy(m => m.Role == SpaceRole.Admin ? 0 : 1)
            .ThenBy(m => m.JoinedAt)
            .ThenBy(m => m.UserProfileId.Value)
            .First();
    }
}
