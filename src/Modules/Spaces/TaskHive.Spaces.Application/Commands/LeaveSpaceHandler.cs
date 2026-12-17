using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Spaces.Application.Commands;

public sealed class LeaveSpaceHandler(ISpacesDbContext db, SpaceRemoval removal)
    : ICommandHandler<LeaveSpaceCommand, Result>
{
    public async ValueTask<Result> Handle(LeaveSpaceCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);
        if (space.Memberships.Count == 1)
        {
            await removal.RemoveAsync(space.Id, cancellationToken);
            return Result.Success();
        }

        return space.Leave(caller.UserProfileId);
    }
}
