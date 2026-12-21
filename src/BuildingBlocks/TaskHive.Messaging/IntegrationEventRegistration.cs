using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging;

public interface IIntegrationEventHandlerRegistration
{
    string Type { get; }

    string Handler { get; }

    Task DispatchAsync(IServiceProvider services, string messageId, BinaryData body, CancellationToken cancellationToken);
}

public sealed class IntegrationEventHandlerRegistration<TEvent, THandler, TContext> : IIntegrationEventHandlerRegistration
    where TEvent : IIntegrationEvent
    where THandler : class, IIntegrationEventHandler<TEvent>
{
    public string Type => OutboxMessage.TypeOf<TEvent>();

    public string Handler => typeof(THandler).Name;

    public Task DispatchAsync(IServiceProvider services, string messageId, BinaryData body, CancellationToken cancellationToken)
    {
        var integrationEvent = JsonSerializer.Deserialize<TEvent>(body.ToString())
            ?? throw new JsonException($"A {Type} message has an empty body.");

        return services.GetRequiredService<IInbox<TContext>>().HandleOnceAsync(
            messageId,
            Handler,
            (provider, token) => provider.GetRequiredService<THandler>().HandleAsync(integrationEvent, token),
            cancellationToken);
    }
}
