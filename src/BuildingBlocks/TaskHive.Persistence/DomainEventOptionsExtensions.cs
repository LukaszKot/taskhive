using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel.Domain;

namespace TaskHive.Persistence;

public static class DomainEventOptionsExtensions
{
    public static DbContextOptionsBuilder UseDomainEventProcessor<TAggregate>(
        this DbContextOptionsBuilder options,
        IServiceProvider services)
        where TAggregate : AggregateRoot =>
        options.AddInterceptors(new DomainEventInterceptor<TAggregate>(
            services.GetRequiredService<IDomainEventProcessor<TAggregate>>(),
            services.GetRequiredService<TimeProvider>()));
}
