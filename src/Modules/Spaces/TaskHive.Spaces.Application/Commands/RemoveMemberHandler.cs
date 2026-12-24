using Mediator;

using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.Application.Commands;

public sealed class RemoveMemberHandler(ISpacesDbContext db, TimeProvider timeProvider) : ICommandHandler<RemoveMemberCommand, Result>
{
    public async ValueTask<Result> Handle(RemoveMemberCommand command, CancellationToken cancellationToken)
    {
        var (space, caller) = await db.LoadAsync(command.ExternalUserId, command.SpaceId, cancellationToken);

        return space.RemoveMember(caller.UserProfileId, new UserProfileId(command.MemberId))
            .OnSuccess(changed => db.OutboxMessages.Add(OutboxMessage.Create(
                new MemberRemovedFromSpace(changed.Id.Value, command.MemberId),
                timeProvider.GetUtcNow())));
    }
}
