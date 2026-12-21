using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging;

public static class IntegrationEventServiceCollectionExtensions
{
    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IIntegrationEventRegistration, IntegrationEventRegistration<TEvent>>());

        return services.AddScoped<IIntegrationEventHandler<TEvent>, THandler>();
    }
}
