using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record RemoveMemberCommand(string ExternalUserId, Guid SpaceId, Guid MemberId) : ICommand<Result>;
