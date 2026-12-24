using TaskHive.SharedKernel.Messaging;
using TaskHive.Spaces.Contracts;

namespace TaskHive.Work.Application.Events;

public sealed class MemberDepartureHandler
    : IIntegrationEventHandler<MemberLeftSpace>, IIntegrationEventHandler<MemberRemovedFromSpace>
{
    public Task HandleAsync(MemberLeftSpace integrationEvent, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task HandleAsync(MemberRemovedFromSpace integrationEvent, CancellationToken cancellationToken) => Task.CompletedTask;
}
