using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record IsSpaceMemberQuery(Guid SpaceId, Guid MemberId) : IQuery<bool>;
