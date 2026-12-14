using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

internal sealed class SyncTable<TContext, TEntity, TId>(TContext context, SyncTableDefinition<TEntity, TId> definition) : ISyncTable
    where TContext : DbContext
    where TEntity : class, ISynced
    where TId : struct
{
    public string Name => definition.Name;

    public string? Validate(SyncMutation mutation) => throw new NotImplementedException();

    public Task<ulong> MinActiveChangeSeqAsync(CancellationToken cancellationToken) => throw new NotImplementedException(context.ContextId.ToString());

    public Task<IReadOnlyList<SyncChange>> ReadChangesAsync(ulong after, ulong before, int take, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task<IMergeTarget?> FindAsync(Guid id, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task<bool> ExistsInAnotherSpaceAsync(Guid id, CancellationToken cancellationToken) => throw new NotImplementedException();

    public IMergeTarget Add(Guid id) => throw new NotImplementedException();
}
