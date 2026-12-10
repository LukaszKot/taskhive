using TaskHive.SharedKernel;

namespace TaskHive.Spaces.Domain;

public sealed class SpaceMembership(Guid spaceId, Guid userProfileId, SpaceRole role) : ISpaceScoped
{
    public Guid SpaceId { get; private set; } = spaceId;

    public Guid UserProfileId { get; private set; } = userProfileId;

    public SpaceRole Role { get; private set; } = role;
}
