using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record LeaveSpaceCommand(string ExternalUserId, Guid SpaceId, Guid? SuccessorId) : ICommand<Result>;
