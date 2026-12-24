using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Spaces.Domain.Events;

public sealed record MemberLeft(SpaceId SpaceId, UserProfileId Member) : IDomainEvent;
