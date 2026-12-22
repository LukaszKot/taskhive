using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public class ServiceBusConsumerTests
{
    private readonly SettlingReceiver _receiver = new();

    [Fact]
    public async Task A_handled_message_is_completed()
    {
        var message = Received(nameof(TestEvent), OutboxMessage.Create(new TestEvent(Guid.NewGuid()), DateTimeOffset.UnixEpoch).Payload);

        await ConsumerWith<SucceedingHandler>().ProcessAsync(new ProcessMessageEventArgs(message, _receiver, TestContext.Current.CancellationToken));

        Assert.Equal(["complete"], _receiver.Settlements);
    }

    [Fact]
    public async Task A_message_no_module_handles_is_dead_lettered()
    {
        var message = Received("SomethingElse", "{}");

        await ConsumerWith<SucceedingHandler>().ProcessAsync(new ProcessMessageEventArgs(message, _receiver, TestContext.Current.CancellationToken));

        Assert.Equal(["dead-letter"], _receiver.Settlements);
    }

    [Fact]
    public async Task A_failing_handler_leaves_the_message_for_the_processor_to_abandon()
    {
        var message = Received(nameof(TestEvent), OutboxMessage.Create(new TestEvent(Guid.NewGuid()), DateTimeOffset.UnixEpoch).Payload);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => ConsumerWith<FailingHandler>().ProcessAsync(new ProcessMessageEventArgs(message, _receiver, TestContext.Current.CancellationToken)));

        Assert.Empty(_receiver.Settlements);
    }

    private static ServiceBusReceivedMessage Received(string subject, string body) =>
        ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString(body), messageId: Guid.NewGuid().ToString(), subject: subject);

    private static ServiceBusConsumer ConsumerWith<THandler>()
        where THandler : class, IIntegrationEventHandler<TestEvent>
    {
        var provider = new ServiceCollection()
            .AddSingleton<IInbox<TestDbContext>, FakeInbox>()
            .AddIntegrationEventHandler<TestEvent, THandler, TestDbContext>()
            .BuildServiceProvider();
        var dispatcher = new IntegrationEventDispatcher(provider, provider.GetServices<IIntegrationEventHandlerRegistration>());

        return new ServiceBusConsumer(new IdleProcessor(), dispatcher, NullLogger<ServiceBusConsumer>.Instance);
    }

    private sealed class SucceedingHandler : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FailingHandler : IIntegrationEventHandler<TestEvent>
    {
        public Task HandleAsync(TestEvent integrationEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The handler failed.");
    }

    private sealed class IdleProcessor : ServiceBusProcessor;

    private sealed class SettlingReceiver : ServiceBusReceiver
    {
        public List<string> Settlements { get; } = [];

        public override Task CompleteMessageAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken = default) =>
            Settle("complete");

        public override Task AbandonMessageAsync(
            ServiceBusReceivedMessage message,
            IDictionary<string, object>? propertiesToModify = null,
            CancellationToken cancellationToken = default) =>
            Settle("abandon");

        public override Task DeadLetterMessageAsync(
            ServiceBusReceivedMessage message,
            string deadLetterReason,
            string? deadLetterErrorDescription = null,
            CancellationToken cancellationToken = default) =>
            Settle("dead-letter");

        public override Task DeadLetterMessageAsync(
            ServiceBusReceivedMessage message,
            IDictionary<string, object>? propertiesToModify = null,
            CancellationToken cancellationToken = default) =>
            Settle("dead-letter");

        public override Task DeadLetterMessageAsync(
            ServiceBusReceivedMessage message,
            IDictionary<string, object>? propertiesToModify,
            string? deadLetterReason,
            string? deadLetterErrorDescription = null,
            CancellationToken cancellationToken = default) =>
            Settle("dead-letter");

        private Task Settle(string settlement)
        {
            Settlements.Add(settlement);

            return Task.CompletedTask;
        }
    }
}
