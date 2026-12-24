using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Spaces.Domain.Events;

public sealed record MemberRemoved(SpaceId SpaceId, UserProfileId Member) : IDomainEvent;
