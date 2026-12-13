using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.ReadModels;

public sealed class MySpaceReadModel
{
    public required SpaceId Id { get; init; }

    public required string Name { get; init; }

    public required SpaceRole Role { get; init; }
}
