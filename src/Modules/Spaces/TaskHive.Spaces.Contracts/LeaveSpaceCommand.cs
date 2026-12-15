using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record LeaveSpaceCommand(string ExternalUserId, Guid SpaceId) : ICommand<Result<Unit>>;
