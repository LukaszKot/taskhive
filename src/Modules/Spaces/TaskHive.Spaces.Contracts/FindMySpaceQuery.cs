using Mediator;

namespace TaskHive.Spaces.Contracts;

public sealed record FindMySpaceQuery(string ExternalUserId, Guid SpaceId) : IQuery<MySpace?>;
