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
            foreach (var message in await store.GetUnsentAsync(BatchSize, cancellationToken))
            {
                await sender.SendMessageAsync(ToServiceBusMessage(message), cancellationToken);
                await store.MarkSentAsync(message, timeProvider.GetUtcNow(), cancellationToken);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SweepAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Publishing the outbox failed, retrying in {Interval}.", Interval);
            }

            await Task.Delay(Interval, timeProvider, stoppingToken);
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
