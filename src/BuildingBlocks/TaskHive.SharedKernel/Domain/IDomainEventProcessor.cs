using TaskHive.SharedKernel.Messaging;

namespace TaskHive.SharedKernel.Domain;

public interface IDomainEventProcessor<TAggregate>
    where TAggregate : AggregateRoot
{
    IEnumerable<IIntegrationEvent> Process(IDomainEvent domainEvent);
}
