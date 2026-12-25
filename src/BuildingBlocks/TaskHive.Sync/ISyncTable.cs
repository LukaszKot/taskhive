using TaskHive.SharedKernel.Results;

namespace TaskHive.Sync;

public interface ISyncTable
{
    string Name { get; }

    Task<ulong> MinActiveChangeSeqAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SyncChange>> ReadChangesAsync(ulong after, ulong before, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<SyncChange>> ReadProjectAsync(Guid projectId, ulong after, ulong before, int take, CancellationToken cancellationToken);

    Task<Result> ApplyAsync(SyncMutation mutation, DateTimeOffset now, CancellationToken cancellationToken);
}

public enum SyncChangeKind
{
    Changed,
    Deleted,
    Removed,
}

public sealed record SyncChange(string Table, ulong ChangeSeq, SyncChangeKind Kind, SyncRow Row);
