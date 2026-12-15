using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Application.Queries;

internal static class MySpaceMapping
{
    public static MySpace ToContract(this MySpaceReadModel space) =>
        new(space.Id.Value, space.Name, space.Role.ToString(), null, nameof(SpaceColour.Blue));
}
