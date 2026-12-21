using Microsoft.Extensions.DependencyInjection;

namespace TaskHive.Messaging;

public enum DispatchResult
{
    Handled,
    UnknownType,
}

public sealed class IntegrationEventDispatcher(IServiceScopeFactory scopes, IEnumerable<IIntegrationEventRegistration> registrations)
{
    public Task<DispatchResult> DispatchAsync(string type, BinaryData body, CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{scopes}{registrations}");
}
