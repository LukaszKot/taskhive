using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Persistence;

public interface IOutboxStore
{
    Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken cancellationToken);

    Task MarkSentAsync(OutboxMessage message, DateTimeOffset at, CancellationToken cancellationToken);
}
