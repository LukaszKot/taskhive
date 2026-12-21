using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging;

public interface IIntegrationEventRegistration
{
    string Type { get; }

    Task DispatchAsync(IServiceProvider services, BinaryData body, CancellationToken cancellationToken);
}

public sealed class IntegrationEventRegistration<TEvent> : IIntegrationEventRegistration
    where TEvent : IIntegrationEvent
{
    public string Type => OutboxMessage.TypeOf<TEvent>();

    public async Task DispatchAsync(IServiceProvider services, BinaryData body, CancellationToken cancellationToken)
    {
        var integrationEvent = JsonSerializer.Deserialize<TEvent>(body.ToString())
            ?? throw new JsonException($"A {Type} message has an empty body.");

        foreach (var handler in services.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.HandleAsync(integrationEvent, cancellationToken);
        }
    }
}
