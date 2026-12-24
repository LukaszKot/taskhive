using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Domain;

namespace TaskHive.Persistence;

public static class DomainEventOptionsExtensions
{
    public static DbContextOptionsBuilder UseDomainEventProcessor<TAggregate>(
        this DbContextOptionsBuilder options,
        IServiceProvider services)
        where TAggregate : AggregateRoot => options;
}
