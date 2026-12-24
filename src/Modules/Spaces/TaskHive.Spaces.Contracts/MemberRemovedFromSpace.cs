using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Spaces.Contracts;

public sealed record MemberRemovedFromSpace(Guid SpaceId, Guid MemberId) : IIntegrationEvent;
