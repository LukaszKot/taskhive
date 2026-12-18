using Mediator;

using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class RemoveMemberHandler(ISpacesDbContext db, SpaceRemoval removal) : ICommandHandler<RemoveMemberCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveMemberCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);
        var member = new UserProfileId(command.MemberId);
        if (member == caller.UserProfileId && space.Memberships.Count == 1)
        {
            await removal.RemoveAsync(space.Id, cancellationToken);
            return Result.Success();
        }

        return space.RemoveMember(caller.UserProfileId, member);
    }
}
