using System.Text.Json;

namespace TaskHive.SharedKernel.Messaging;

public sealed class OutboxMessage
{
    private OutboxMessage(Guid id, string type, string payload, DateTimeOffset publishAt)
    {
        Id = id;
        Type = type;
        Payload = payload;
        PublishAt = publishAt;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; }

    public string Payload { get; private set; }

    public DateTimeOffset PublishAt { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public static string TypeOf<TEvent>()
        where TEvent : IIntegrationEvent => typeof(TEvent).Name;

    public static OutboxMessage Create<TEvent>(TEvent integrationEvent, DateTimeOffset publishAt)
        where TEvent : IIntegrationEvent =>
        new(
            Guid.CreateVersion7(),
            integrationEvent.GetType().Name,
            JsonSerializer.Serialize(integrationEvent, integrationEvent.GetType()),
            publishAt);

    public void MarkSent(DateTimeOffset at) => SentAt = at;
}
