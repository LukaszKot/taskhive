using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.ReadModels;

public sealed class MySpaceReadModel
{
    public required SpaceId Id { get; init; }

    public required SpaceName Name { get; init; }

    public required SpaceRole Role { get; init; }

    public required SpaceEmoji? Emoji { get; init; }

    public required Colour Colour { get; init; }

    public required UserProfileId MemberId { get; init; }
}
