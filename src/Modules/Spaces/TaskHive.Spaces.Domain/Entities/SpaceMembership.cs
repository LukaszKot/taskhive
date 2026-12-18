using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Domain.Entities;

public sealed class SpaceMembership(SpaceId spaceId, UserProfileId userProfileId, SpaceRole role, DateTimeOffset joinedAt)
    : ISpaceScoped
{
    public SpaceId SpaceId { get; private set; } = spaceId;

    public UserProfileId UserProfileId { get; private set; } = userProfileId;

    public SpaceRole Role { get; private set; } = role;

    public DateTimeOffset JoinedAt { get; private set; } = joinedAt;

    internal void ChangeRole(SpaceRole role) => Role = role;
}
