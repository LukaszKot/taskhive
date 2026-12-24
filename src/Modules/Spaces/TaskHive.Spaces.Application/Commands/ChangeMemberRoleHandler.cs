using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class ChangeMemberRoleHandler(ISpacesDbContext db) : ICommandHandler<ChangeMemberRoleCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeMemberRoleCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);

        return SpaceRole.Create(command.Role)
            .OnSuccess(role => space.ChangeRole(caller.UserProfileId, new UserProfileId(command.MemberId), role));
    }
}
