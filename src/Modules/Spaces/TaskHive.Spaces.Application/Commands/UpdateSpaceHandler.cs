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
        var canChangeSettings = caller.Role == SpaceRole.Member
            ? Error.Forbidden("Only the owner and admins can change a space's settings.")
            : Result.Success();

        return canChangeSettings
            .OnSuccess(() => space.ChangeSettings(command.Name, command.Emoji, command.Colour))
            .OnSuccess(changed => changed.ToContract(caller.Role, caller.UserProfileId));
    }
}
