using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TaskHive.Messaging;

public sealed class OutboxPublisher(
    IServiceScopeFactory scopes,
    ServiceBusSender sender,
    TimeProvider timeProvider,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    public const int BatchSize = 100;

    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    public Task SweepAsync(CancellationToken cancellationToken) =>
        throw new NotImplementedException($"{scopes}{sender}{timeProvider}{logger}");

    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        throw new NotImplementedException();
}
