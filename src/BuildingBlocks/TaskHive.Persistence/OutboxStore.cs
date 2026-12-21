using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Persistence;

public sealed class OutboxStore<TContext>(TContext context) : IOutboxStore
    where TContext : SpaceScopedDbContext
{
    public Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken cancellationToken) =>
        throw new NotImplementedException(context.GetType().Name);

    public Task MarkSentAsync(OutboxMessage message, DateTimeOffset at, CancellationToken cancellationToken) =>
        throw new NotImplementedException(context.GetType().Name);
}
