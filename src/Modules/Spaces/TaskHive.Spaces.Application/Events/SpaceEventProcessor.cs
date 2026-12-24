using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.Messaging;
using TaskHive.Spaces.Contracts;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Events;

namespace TaskHive.Spaces.Application.Events;

public sealed class SpaceEventProcessor : IDomainEventProcessor<Space>
{
    public IEnumerable<IIntegrationEvent> Process(IDomainEvent domainEvent) => domainEvent switch
    {
        MemberLeft left => [new MemberLeftSpace(left.SpaceId.Value, left.Member.Value)],
        MemberRemoved removed => [new MemberRemovedFromSpace(removed.SpaceId.Value, removed.Member.Value)],
        _ => [],
    };
}
