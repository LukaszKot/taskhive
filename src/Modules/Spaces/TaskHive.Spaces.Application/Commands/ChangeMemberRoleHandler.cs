using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class ChangeMemberRoleHandler(ISpacesDbContext db) : ICommandHandler<ChangeMemberRoleCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeMemberRoleCommand command, CancellationToken cancellationToken)
    {
        if (!Enum.GetNames<SpaceRole>().Contains(command.Role))
        {
            return Error.Validation($"'{command.Role}' is not a space role. Use Owner, Admin or Member.");
        }

        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);

        return space.ChangeRole(caller.UserProfileId, new UserProfileId(command.MemberId), Enum.Parse<SpaceRole>(command.Role));
    }
}
