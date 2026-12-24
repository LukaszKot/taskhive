using Mediator;

using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class LeaveSpaceHandler(ISpacesDbContext db, SpaceRemoval removal, TimeProvider timeProvider)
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

        var successor = command.SuccessorId is { } id ? new UserProfileId(id) : (UserProfileId?)null;

        return space.Leave(caller.UserProfileId, successor)
            .OnSuccess(left => db.OutboxMessages.Add(OutboxMessage.Create(
                new MemberLeftSpace(left.Id.Value, caller.UserProfileId.Value),
                timeProvider.GetUtcNow())));
    }
}
