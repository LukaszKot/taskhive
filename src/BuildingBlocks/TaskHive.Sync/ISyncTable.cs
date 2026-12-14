namespace TaskHive.Sync;

public interface ISyncTable
{
    string Name { get; }

    string? Validate(SyncMutation mutation);

    Task<ulong> MinActiveChangeSeqAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SyncChange>> ReadChangesAsync(ulong after, ulong before, int take, CancellationToken cancellationToken);

    Task<IMergeTarget?> FindAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsInAnotherSpaceAsync(Guid id, CancellationToken cancellationToken);

    IMergeTarget Add(Guid id);
}

public sealed record SyncChange(string Table, ulong ChangeSeq, bool IsDeleted, SyncRow Row);
