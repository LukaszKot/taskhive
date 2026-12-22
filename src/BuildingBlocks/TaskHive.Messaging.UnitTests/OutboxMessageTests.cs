using System.Text.Json;

using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Messaging.UnitTests;

public class OutboxMessageTests
{
    [Fact]
    public void An_event_passed_as_the_interface_keeps_its_own_type_and_fields()
    {
        var integrationEvent = new TestEvent(Guid.NewGuid());

        var message = OutboxMessage.Create<IIntegrationEvent>(integrationEvent, DateTimeOffset.UnixEpoch);

        Assert.Equal(nameof(TestEvent), message.Type);
        Assert.Equal(integrationEvent, JsonSerializer.Deserialize<TestEvent>(message.Payload));
    }
}
