using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public class OutboxPublisherTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _clock = new(Now);

    private readonly RecordingSender _sender = new();

    [Fact]
    public async Task Sweep_sends_due_messages_and_marks_them_sent()
    {
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now.AddMinutes(-1));
        var store = new FakeOutboxStore(message);

        await PublisherFor(store).SweepAsync(TestContext.Current.CancellationToken);

        var sent = Assert.Single(_sender.Sent);
        Assert.Equal(message.Id.ToString(), sent.MessageId);
        Assert.Equal(nameof(TestEvent), sent.Subject);
        Assert.Equal(message.Payload, sent.Body.ToString());
        Assert.Equal(default, sent.ScheduledEnqueueTime);
        Assert.Equal(Now, message.SentAt);
    }

    [Fact]
    public async Task Sweep_schedules_a_future_message_at_its_publish_time()
    {
        var publishAt = Now.AddDays(30);
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), publishAt);

        await PublisherFor(new FakeOutboxStore(message)).SweepAsync(TestContext.Current.CancellationToken);

        Assert.Equal(publishAt, Assert.Single(_sender.Sent).ScheduledEnqueueTime);
        Assert.Equal(Now, message.SentAt);
    }

    [Fact]
    public async Task A_failed_send_leaves_the_message_unsent()
    {
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);
        _sender.FailingIds.Add(message.Id.ToString());

        await PublisherFor(new FakeOutboxStore(message)).SweepAsync(TestContext.Current.CancellationToken);

        Assert.Null(message.SentAt);
    }

    [Fact]
    public async Task A_message_that_fails_to_send_does_not_hold_back_the_next_one()
    {
        var failing = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now.AddMinutes(-2));
        var next = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now.AddMinutes(-1));
        _sender.FailingIds.Add(failing.Id.ToString());

        await PublisherFor(new FakeOutboxStore(failing, next)).SweepAsync(TestContext.Current.CancellationToken);

        Assert.Null(failing.SentAt);
        Assert.Equal(Now, next.SentAt);
    }

    [Fact]
    public async Task A_module_outbox_that_fails_does_not_hold_back_the_others()
    {
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);

        await PublisherFor(new FakeOutboxStore { FailReading = true }, new FakeOutboxStore(message))
            .SweepAsync(TestContext.Current.CancellationToken);

        Assert.Equal(Now, message.SentAt);
    }

    [Fact]
    public async Task A_message_sent_but_not_marked_is_sent_again_on_the_next_sweep()
    {
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);
        var store = new FakeOutboxStore(message) { FailMarking = true };
        var publisher = PublisherFor(store);

        await publisher.SweepAsync(TestContext.Current.CancellationToken);
        store.FailMarking = false;
        await publisher.SweepAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, _sender.Sent.Count(sent => sent.MessageId == message.Id.ToString()));
        Assert.Equal(Now, message.SentAt);
    }

    [Fact]
    public async Task Sweep_publishes_from_every_module_outbox()
    {
        var first = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);
        var second = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);

        await PublisherFor(new FakeOutboxStore(first), new FakeOutboxStore(second)).SweepAsync(TestContext.Current.CancellationToken);

        Assert.Equal([first.Id.ToString(), second.Id.ToString()], _sender.Sent.Select(sent => sent.MessageId));
        Assert.NotNull(first.SentAt);
        Assert.NotNull(second.SentAt);
    }

    [Fact]
    public async Task Sweep_leaves_sent_messages_alone()
    {
        var message = OutboxMessage.Create(new TestEvent(Guid.NewGuid()), Now);
        var publisher = PublisherFor(new FakeOutboxStore(message));

        await publisher.SweepAsync(TestContext.Current.CancellationToken);
        await publisher.SweepAsync(TestContext.Current.CancellationToken);

        Assert.Single(_sender.Sent);
    }

    private OutboxPublisher PublisherFor(params FakeOutboxStore[] stores)
    {
        var services = new ServiceCollection();
        foreach (var store in stores)
        {
            services.AddSingleton<IOutboxStore>(store);
        }

        return new OutboxPublisher(
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            _sender,
            _clock,
            NullLogger<OutboxPublisher>.Instance);
    }

    private sealed class FakeOutboxStore(params OutboxMessage[] messages) : IOutboxStore
    {
        public bool FailMarking { get; set; }

        public bool FailReading { get; init; }

        public Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken cancellationToken) =>
            FailReading
                ? throw new InvalidOperationException("The database is unavailable.")
                : Task.FromResult<IReadOnlyList<OutboxMessage>>(
                    messages.Where(message => message.SentAt is null).OrderBy(message => message.PublishAt).Take(count).ToList());

        public Task MarkSentAsync(OutboxMessage message, DateTimeOffset at, CancellationToken cancellationToken)
        {
            if (FailMarking)
            {
                throw new InvalidOperationException("The database is unavailable.");
            }

            message.MarkSent(at);

            return Task.CompletedTask;
        }
    }

    private sealed class RecordingSender : ServiceBusSender
    {
        public List<ServiceBusMessage> Sent { get; } = [];

        public HashSet<string> FailingIds { get; } = [];

        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
        {
            if (FailingIds.Contains(message.MessageId))
            {
                throw new ServiceBusException("Service Bus is unavailable.", ServiceBusFailureReason.ServiceCommunicationProblem);
            }

            Sent.Add(message);

            return Task.CompletedTask;
        }
    }
}
