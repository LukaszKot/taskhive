namespace TaskHive.Persistence;

public sealed class InboxMessage(string messageId, string handler, DateTimeOffset handledAt)
{
    public string MessageId { get; private set; } = messageId;

    public string Handler { get; private set; } = handler;

    public DateTimeOffset HandledAt { get; private set; } = handledAt;
}
