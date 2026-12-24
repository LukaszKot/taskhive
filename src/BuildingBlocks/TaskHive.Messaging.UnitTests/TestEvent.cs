using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public sealed record TestEvent(Guid Id) : IIntegrationEvent;
