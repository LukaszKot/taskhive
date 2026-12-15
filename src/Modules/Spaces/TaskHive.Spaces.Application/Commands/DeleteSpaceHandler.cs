using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class DeleteSpaceHandler(ISpacesDbContext db, SpaceRemoval removal)
    : ICommandHandler<DeleteSpaceCommand, Result<Unit>>
{
    public async ValueTask<Result<Unit>> Handle(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);
        if (caller.Role != SpaceRole.Owner)
        {
            return Error.Forbidden("Only the owner can delete a space.");
        }

        await removal.RemoveAsync(space.Id, cancellationToken);

        return Unit.Value;
    }
}
