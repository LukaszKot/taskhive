using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

internal static class MySpaceMapping
{
    public static MySpace ToContract(this MySpaceReadModel space) =>
        new(space.Id.Value, space.Name.Value, space.Role.ToString(), space.Emoji?.Value, space.Colour.Value, space.MemberId.Value);

    public static MySpace ToContract(this Space space, SpaceRole role, UserProfileId member) =>
        new(space.Id.Value, space.Name.Value, role.ToString(), space.Emoji?.Value, space.Colour.Value, member.Value);
}
