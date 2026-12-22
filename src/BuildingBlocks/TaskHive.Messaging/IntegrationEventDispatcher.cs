namespace TaskHive.Messaging;

public enum DispatchResult
{
    Handled,
    UnknownType,
}

public sealed class IntegrationEventDispatcher(IServiceProvider services, IEnumerable<IIntegrationEventHandlerRegistration> registrations)
{
    private readonly ILookup<string, IIntegrationEventHandlerRegistration> _registrations =
        registrations.ToLookup(registration => registration.Type);

    public async Task<DispatchResult> DispatchAsync(string type, string messageId, BinaryData body, CancellationToken cancellationToken)
    {
        if (!_registrations.Contains(type))
        {
            return DispatchResult.UnknownType;
        }

        foreach (var registration in _registrations[type])
        {
            await registration.DispatchAsync(services, messageId, body, cancellationToken);
        }

        return DispatchResult.Handled;
    }
}
