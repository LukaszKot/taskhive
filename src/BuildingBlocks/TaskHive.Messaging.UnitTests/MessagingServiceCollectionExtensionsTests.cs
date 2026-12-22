using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace TaskHive.Messaging.UnitTests;

public class MessagingServiceCollectionExtensionsTests
{
    [Fact]
    public async Task Without_a_Service_Bus_namespace_nothing_runs_in_the_background()
    {
        await using var provider = ProviderFor(new Dictionary<string, string?>());

        Assert.Empty(provider.GetServices<IHostedService>());
        Assert.NotNull(provider.GetRequiredService<IntegrationEventDispatcher>());
    }

    [Fact]
    public async Task With_a_Service_Bus_namespace_the_publisher_and_consumer_run_in_the_background()
    {
        await using var provider = ProviderFor(new Dictionary<string, string?>
        {
            ["ServiceBus:FullyQualifiedNamespace"] = "sbns-test.servicebus.windows.net",
            ["ServiceBus:QueueName"] = "background-work",
            ["AZURE_CLIENT_ID"] = Guid.NewGuid().ToString(),
        });

        Assert.Equal(
            [typeof(OutboxPublisher), typeof(ServiceBusConsumer)],
            provider.GetServices<IHostedService>().Select(service => service.GetType()));
    }

    private static ServiceProvider ProviderFor(Dictionary<string, string?> settings) =>
        new ServiceCollection()
            .AddSingleton(TimeProvider.System)
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddMessaging(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .BuildServiceProvider();
}
