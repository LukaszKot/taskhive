using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Messaging;

namespace TaskHive.Persistence;

public sealed class OutboxStore<TContext>(TContext context) : IOutboxStore
    where TContext : SpaceScopedDbContext
{
    public async Task<IReadOnlyList<OutboxMessage>> GetUnsentAsync(int count, CancellationToken cancellationToken) =>
        await context.Set<OutboxMessage>()
            .Where(message => message.SentAt == null)
            .OrderBy(message => message.PublishAt)
            .Take(count)
            .ToListAsync(cancellationToken);

    public async Task MarkSentAsync(OutboxMessage message, DateTimeOffset at, CancellationToken cancellationToken)
    {
        message.MarkSent(at);

        await context.SaveChangesAsync(cancellationToken);
    }
}
