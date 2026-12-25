using System.Text.Json;

using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Sync;

public sealed record PullChangesQuery(string? Cursor, Guid? ProjectId = null) : IQuery<Result<SyncPage>>;

public sealed record SyncPage(
    IReadOnlyDictionary<string, IReadOnlyList<SyncRow>> Changes,
    IReadOnlyDictionary<string, IReadOnlyList<Guid>> Tombstones,
    IReadOnlyDictionary<string, IReadOnlyList<Guid>> Removals,
    string Cursor,
    bool HasMore);

public sealed record SyncRow(
    Guid Id,
    IReadOnlyDictionary<string, JsonElement> Fields,
    IReadOnlyDictionary<string, string> Clocks);

public sealed class PullChangesHandler(IEnumerable<ISyncTable> tables, SyncOptions options)
    : IQueryHandler<PullChangesQuery, Result<SyncPage>>
{
    public async ValueTask<Result<SyncPage>> Handle(PullChangesQuery query, CancellationToken cancellationToken)
    {
        if (!SyncCursor.TryDecode(query.Cursor, out var after))
        {
            return Error.Validation("The cursor is not valid.");
        }

        var syncTables = tables.ToList();
        var changes = new List<SyncChange>();
        if (syncTables.Count > 0)
        {
            var before = await syncTables[0].MinActiveChangeSeqAsync(cancellationToken);
            foreach (var table in syncTables)
            {
                changes.AddRange(query.ProjectId is { } projectId
                    ? await table.ReadProjectAsync(projectId, after, before, options.PageSize + 1, cancellationToken)
                    : await table.ReadChangesAsync(after, before, options.PageSize + 1, cancellationToken));
            }
        }

        var page = changes.OrderBy(change => change.ChangeSeq).Take(options.PageSize).ToList();

        return new SyncPage(
            page.Where(change => change.Kind == SyncChangeKind.Changed)
                .GroupBy(change => change.Table)
                .ToDictionary(group => group.Key, group => (IReadOnlyList<SyncRow>)[.. group.Select(change => change.Row)]),
            IdsOf(page, SyncChangeKind.Deleted),
            IdsOf(page, SyncChangeKind.Removed),
            SyncCursor.Encode(page.Count > 0 ? page[^1].ChangeSeq : after),
            changes.Count > page.Count);
    }

    private static Dictionary<string, IReadOnlyList<Guid>> IdsOf(IEnumerable<SyncChange> page, SyncChangeKind kind) =>
        page.Where(change => change.Kind == kind)
            .GroupBy(change => change.Table)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)[.. group.Select(change => change.Row.Id)]);
}
