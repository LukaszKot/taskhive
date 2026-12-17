using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class DeleteSpaceHandler(ISpacesDbContext db, SpaceRemoval removal)
    : ICommandHandler<DeleteSpaceCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteSpaceCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);
        var isOwner = caller.Role == SpaceRole.Owner
            ? Result.Success()
            : Error.Forbidden("Only the owner can delete a space.");

        return await isOwner.OnSuccessAsync(() => removal.RemoveAsync(space.Id, cancellationToken));
    }
}
