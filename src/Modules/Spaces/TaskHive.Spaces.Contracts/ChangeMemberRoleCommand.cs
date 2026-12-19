using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Contracts;

public sealed record ChangeMemberRoleCommand(string ExternalUserId, Guid SpaceId, Guid MemberId, string Role) : ICommand<Result>;
