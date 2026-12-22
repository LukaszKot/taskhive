using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging;

public static class IntegrationEventServiceCollectionExtensions
{
    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler, TContext>(this IServiceCollection services)
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
        where TContext : SpaceScopedDbContext
    {
        services.TryAddSingleton<IInbox<TContext>, Inbox<TContext>>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            IIntegrationEventHandlerRegistration,
            IntegrationEventHandlerRegistration<TEvent, THandler, TContext>>());

        return services.AddScoped<THandler>();
    }
}
