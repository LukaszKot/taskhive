using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Persistence;

internal sealed class DomainEventInterceptor<TAggregate>(IDomainEventProcessor<TAggregate> processor, TimeProvider timeProvider)
    : SaveChangesInterceptor
    where TAggregate : AggregateRoot
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        WriteOutbox(eventData.Context!);

        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        WriteOutbox(eventData.Context!);

        return ValueTask.FromResult(result);
    }

    private void WriteOutbox(DbContext context)
    {
        var aggregates = context.ChangeTracker.Entries<TAggregate>().Select(entry => entry.Entity).ToList();
        foreach (var aggregate in aggregates)
        {
            context.Set<OutboxMessage>().AddRange(aggregate.DomainEvents
                .SelectMany(processor.Process)
                .Select(integrationEvent => OutboxMessage.Create(integrationEvent, timeProvider.GetUtcNow())));
            aggregate.ClearDomainEvents();
        }
    }
}
