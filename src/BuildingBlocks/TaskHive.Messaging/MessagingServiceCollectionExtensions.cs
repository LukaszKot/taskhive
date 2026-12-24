using Azure.Identity;
using Azure.Messaging.ServiceBus;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TaskHive.Messaging;

public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IntegrationEventDispatcher>();

        var fullyQualifiedNamespace = configuration["ServiceBus:FullyQualifiedNamespace"];
        if (string.IsNullOrEmpty(fullyQualifiedNamespace))
        {
            return services;
        }

        var queueName = configuration["ServiceBus:QueueName"]
            ?? throw new InvalidOperationException("ServiceBus:QueueName is not set.");
        var clientId = configuration["AZURE_CLIENT_ID"]
            ?? throw new InvalidOperationException("AZURE_CLIENT_ID is not set.");

        return services
            .AddSingleton(_ => new ServiceBusClient(
                fullyQualifiedNamespace,
                new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId))))
            .AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateSender(queueName))
            .AddSingleton(provider => provider.GetRequiredService<ServiceBusClient>().CreateProcessor(
                queueName,
                new ServiceBusProcessorOptions { AutoCompleteMessages = false, MaxConcurrentCalls = 1 }))
            .AddHostedService<OutboxPublisher>()
            .AddHostedService<ServiceBusConsumer>();
    }
}
