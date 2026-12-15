using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

internal static class MySpaceMapping
{
    public static MySpace ToContract(this MySpaceReadModel space) =>
        new(space.Id.Value, space.Name, space.Role.ToString(), space.Emoji, space.Colour.ToString());

    public static MySpace ToContract(this Space space, SpaceRole role) =>
        new(space.Id.Value, space.Name, role.ToString(), space.Emoji, space.Colour.ToString());
}
