using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record GetSpaceOwnerQuery(Guid SpaceId) : IQuery<Guid?>;
