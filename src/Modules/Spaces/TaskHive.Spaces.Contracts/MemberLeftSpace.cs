using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Spaces.Contracts;

public sealed record MemberLeftSpace(Guid SpaceId, Guid MemberId) : IIntegrationEvent;
