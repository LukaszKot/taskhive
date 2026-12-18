using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record GetSpaceMembersQuery(string ExternalUserId, Guid SpaceId) : IQuery<IReadOnlyList<SpaceMember>>;
