using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TaskHive.Messaging;

public sealed class ServiceBusConsumer(
    ServiceBusProcessor processor,
    IntegrationEventDispatcher dispatcher,
    ILogger<ServiceBusConsumer> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        processor.ProcessMessageAsync += ProcessAsync;
        processor.ProcessErrorAsync += LogErrorAsync;

        return processor.StartProcessingAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => processor.StopProcessingAsync(cancellationToken);

    public async Task ProcessAsync(ProcessMessageEventArgs args)
    {
        var message = args.Message;
        var result = await dispatcher.DispatchAsync(message.Subject ?? "", message.MessageId, message.Body, args.CancellationToken);

        if (result == DispatchResult.UnknownType)
        {
            await args.DeadLetterMessageAsync(
                message,
                "UnknownType",
                $"No module handles {message.Subject}.",
                args.CancellationToken);
            return;
        }

        await args.CompleteMessageAsync(message, args.CancellationToken);
    }

    private Task LogErrorAsync(ProcessErrorEventArgs args)
    {
        logger.LogError(args.Exception, "Processing a Service Bus message failed ({ErrorSource}).", args.ErrorSource);

        return Task.CompletedTask;
    }
}
