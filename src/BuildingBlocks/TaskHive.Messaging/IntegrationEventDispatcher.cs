using Microsoft.Extensions.DependencyInjection;

namespace TaskHive.Messaging;

public enum DispatchResult
{
    Handled,
    UnknownType,
}

public sealed class IntegrationEventDispatcher(IServiceScopeFactory scopes, IEnumerable<IIntegrationEventRegistration> registrations)
{
    private readonly Dictionary<string, IIntegrationEventRegistration> _registrations =
        registrations.ToDictionary(registration => registration.Type);

    public async Task<DispatchResult> DispatchAsync(string type, BinaryData body, CancellationToken cancellationToken)
    {
        if (!_registrations.TryGetValue(type, out var registration))
        {
            return DispatchResult.UnknownType;
        }

        await using var scope = scopes.CreateAsyncScope();
        await registration.DispatchAsync(scope.ServiceProvider, body, cancellationToken);

        return DispatchResult.Handled;
    }
}
