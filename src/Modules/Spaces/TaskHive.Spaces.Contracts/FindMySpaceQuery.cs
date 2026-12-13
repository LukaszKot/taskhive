using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record FindMySpaceQuery(string ExternalUserId, Guid SpaceId) : IQuery<Result<MySpace>>;
