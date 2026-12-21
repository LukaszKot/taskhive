using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging;

public sealed class OutboxPublisher(
    IServiceScopeFactory scopes,
    ServiceBusSender sender,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    public const int BatchSize = 100;

    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();

        foreach (var store in scope.ServiceProvider.GetServices<IOutboxStore>())
        {
            IReadOnlyList<OutboxMessage> messages;
            try
            {
                messages = await store.GetUnsentAsync(BatchSize, cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Reading the outbox of {Store} failed, retrying in {Interval}.", store.GetType(), Interval);
                continue;
            }

            foreach (var message in messages)
            {
                await PublishAsync(store, message, cancellationToken);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SweepAsync(stoppingToken);
            await Task.Delay(Interval, timeProvider, stoppingToken);
        }
    }

    private async Task PublishAsync(IOutboxStore store, OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await sender.SendMessageAsync(ToServiceBusMessage(message), cancellationToken);
            await store.MarkSentAsync(message, timeProvider.GetUtcNow(), cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Publishing outbox message {MessageId} ({Type}) failed, retrying in {Interval}.", message.Id, message.Type, Interval);
        }
    }

    private ServiceBusMessage ToServiceBusMessage(OutboxMessage message)
    {
        var serviceBusMessage = new ServiceBusMessage(message.Payload)
        {
            MessageId = message.Id.ToString(),
            Subject = message.Type,
            ContentType = "application/json",
        };

        if (message.PublishAt > timeProvider.GetUtcNow())
        {
            serviceBusMessage.ScheduledEnqueueTime = message.PublishAt;
        }

        return serviceBusMessage;
    }
}
