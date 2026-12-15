using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Application.Queries;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class UpdateSpaceHandler(ISpacesDbContext db) : ICommandHandler<UpdateSpaceCommand, Result<MySpace>>
{
    public async ValueTask<Result<MySpace>> Handle(UpdateSpaceCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);
        if (caller.Role == SpaceRole.Member)
        {
            return Error.Forbidden("Only the owner and admins can change a space's settings.");
        }

        var colour = SpaceColours.Parse(command.Colour);
        if (!colour.IsSuccess)
        {
            return colour.Error!;
        }

        var changed = space.ChangeSettings(command.Name, command.Emoji, colour.Value);
        if (!changed.IsSuccess)
        {
            return changed.Error!;
        }

        return space.ToContract(caller.Role);
    }
}
