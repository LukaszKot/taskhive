using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public class IntegrationEventDispatcherTests
{
    private readonly HandledEvents _handled = new();

    [Fact]
    public async Task Dispatch_calls_the_handler_with_the_deserialized_event()
    {
        var integrationEvent = new TestEvent(Guid.NewGuid());
        var dispatcher = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FirstHandler>());

        var result = await dispatcher.DispatchAsync(nameof(TestEvent), BodyOf(integrationEvent), TestContext.Current.CancellationToken);

        Assert.Equal(DispatchResult.Handled, result);
        Assert.Equal([(nameof(FirstHandler), integrationEvent)], _handled.Events);
    }

    [Fact]
    public async Task Dispatch_calls_every_handler_for_the_event()
    {
        var integrationEvent = new TestEvent(Guid.NewGuid());
        var dispatcher = DispatcherFor(services => services
            .AddIntegrationEventHandler<TestEvent, FirstHandler>()
            .AddIntegrationEventHandler<TestEvent, SecondHandler>());

        await dispatcher.DispatchAsync(nameof(TestEvent), BodyOf(integrationEvent), TestContext.Current.CancellationToken);

        Assert.Equal([nameof(FirstHandler), nameof(SecondHandler)], _handled.Events.Select(handled => handled.Handler));
    }

    [Fact]
    public async Task Dispatch_reports_a_type_no_module_handles()
    {
        var dispatcher = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FirstHandler>());

        var result = await dispatcher.DispatchAsync("SomethingElse", BinaryData.FromString("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(DispatchResult.UnknownType, result);
        Assert.Empty(_handled.Events);
    }

    [Fact]
    public async Task A_failing_handler_fails_the_dispatch()
    {
        var dispatcher = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FailingHandler>());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.DispatchAsync(nameof(TestEvent), BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Each_dispatch_resolves_handlers_in_a_new_scope()
    {
        var dispatcher = DispatcherFor(services => services
            .AddScoped<ScopeMarker>()
            .AddIntegrationEventHandler<TestEvent, ScopeRecordingHandler>());

        await dispatcher.DispatchAsync(nameof(TestEvent), BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken);
        await dispatcher.DispatchAsync(nameof(TestEvent), BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken);

        Assert.Equal(2, _handled.Scopes.Distinct().Count());
    }

    private static BinaryData BodyOf(TestEvent integrationEvent) =>
        BinaryData.FromString(OutboxMessage.Create(integrationEvent, DateTimeOffset.UnixEpoch).Payload);

    private IntegrationEventDispatcher DispatcherFor(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection().AddSingleton(_handled);
        register(services);
        var provider = services.BuildServiceProvider();

        return new IntegrationEventDispatcher(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetServices<IIntegrationEventRegistration>());
    }

    private sealed class HandledEvents
    {
        public List<(string Handler, TestEvent Event)> Events { get; } = [];

        public List<ScopeMarker> Scopes { get; } = [];
    }

    private sealed class ScopeMarker;

    private sealed class FirstHandler(HandledEvents handled) : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken)
        {
            handled.Events.Add((nameof(FirstHandler), integrationEvent));

            return Task.CompletedTask;
        }
    }

    private sealed class SecondHandler(HandledEvents handled) : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken)
        {
            handled.Events.Add((nameof(SecondHandler), integrationEvent));

            return Task.CompletedTask;
        }
    }

    private sealed class FailingHandler : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The handler failed.");
    }

    private sealed class ScopeRecordingHandler(HandledEvents handled, ScopeMarker scope) : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken)
        {
            handled.Scopes.Add(scope);

            return Task.CompletedTask;
        }
    }
}
