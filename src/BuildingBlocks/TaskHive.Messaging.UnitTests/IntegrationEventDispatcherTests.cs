using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public class IntegrationEventDispatcherTests
{
    private readonly HandledEvents _handled = new();

    [Fact]
    public async Task Dispatch_calls_the_handler_with_the_deserialized_event()
    {
        var integrationEvent = new TestEvent(Guid.NewGuid());
        var (dispatcher, _) = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FirstHandler, TestDbContext>());

        var result = await dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(integrationEvent), TestContext.Current.CancellationToken);

        Assert.Equal(DispatchResult.Handled, result);
        Assert.Equal([(nameof(FirstHandler), integrationEvent)], _handled.Events);
    }

    [Fact]
    public async Task Dispatch_calls_every_handler_for_the_event()
    {
        var (dispatcher, _) = DispatcherFor(services => services
            .AddIntegrationEventHandler<TestEvent, FirstHandler, TestDbContext>()
            .AddIntegrationEventHandler<TestEvent, SecondHandler, TestDbContext>());

        await dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken);

        Assert.Equal([nameof(FirstHandler), nameof(SecondHandler)], _handled.Events.Select(handled => handled.Handler));
    }

    [Fact]
    public async Task Dispatch_reports_a_type_no_module_handles()
    {
        var (dispatcher, _) = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FirstHandler, TestDbContext>());

        var result = await dispatcher.DispatchAsync("SomethingElse", "message-1", BinaryData.FromString("{}"), TestContext.Current.CancellationToken);

        Assert.Equal(DispatchResult.UnknownType, result);
        Assert.Empty(_handled.Events);
    }

    [Fact]
    public async Task A_failing_handler_fails_the_dispatch()
    {
        var (dispatcher, _) = DispatcherFor(services => services.AddIntegrationEventHandler<TestEvent, FailingHandler, TestDbContext>());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Each_handler_goes_through_the_inbox_under_the_message_id_and_its_own_name()
    {
        var (dispatcher, inbox) = DispatcherFor(services => services
            .AddIntegrationEventHandler<TestEvent, FirstHandler, TestDbContext>()
            .AddIntegrationEventHandler<TestEvent, SecondHandler, TestDbContext>());

        await dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(new TestEvent(Guid.NewGuid())), TestContext.Current.CancellationToken);

        Assert.Equal([("message-1", nameof(FirstHandler)), ("message-1", nameof(SecondHandler))], inbox.Handled.Order());
    }

    [Fact]
    public async Task A_redelivered_message_runs_only_the_handler_that_failed()
    {
        var integrationEvent = new TestEvent(Guid.NewGuid());
        var (dispatcher, _) = DispatcherFor(services => services
            .AddIntegrationEventHandler<TestEvent, FirstHandler, TestDbContext>()
            .AddIntegrationEventHandler<TestEvent, FailsOnceHandler, TestDbContext>());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(integrationEvent), TestContext.Current.CancellationToken));
        await dispatcher.DispatchAsync(nameof(TestEvent), "message-1", BodyOf(integrationEvent), TestContext.Current.CancellationToken);

        Assert.Equal(
            [nameof(FirstHandler), nameof(FailsOnceHandler)],
            _handled.Events.Select(handled => handled.Handler));
    }

    private static BinaryData BodyOf(TestEvent integrationEvent) =>
        BinaryData.FromString(OutboxMessage.Create(integrationEvent, DateTimeOffset.UnixEpoch).Payload);

    private (IntegrationEventDispatcher Dispatcher, FakeInbox Inbox) DispatcherFor(Action<IServiceCollection> register)
    {
        var services = new ServiceCollection()
            .AddSingleton(_handled)
            .AddSingleton<FakeInbox>()
            .AddSingleton<IInbox<TestDbContext>>(provider => provider.GetRequiredService<FakeInbox>());
        register(services);
        var provider = services.BuildServiceProvider();

        return (
            new IntegrationEventDispatcher(provider, provider.GetServices<IIntegrationEventHandlerRegistration>()),
            provider.GetRequiredService<FakeInbox>());
    }

    private sealed class HandledEvents
    {
        public List<(string Handler, TestEvent Event)> Events { get; } = [];

        public int Failures { get; set; }
    }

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

    private sealed class FailsOnceHandler(HandledEvents handled) : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken)
        {
            if (handled.Failures++ == 0)
            {
                throw new InvalidOperationException("The handler failed once.");
            }

            handled.Events.Add((nameof(FailsOnceHandler), integrationEvent));

            return Task.CompletedTask;
        }
    }
}
