using System.Text.Json;

using Mediator;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Sync;

public sealed record PullChangesQuery(string? Cursor) : IQuery<Result<SyncPage>>;

public sealed record SyncPage(
    IReadOnlyDictionary<string, IReadOnlyList<SyncRow>> Changes,
    IReadOnlyDictionary<string, IReadOnlyList<Guid>> Tombstones,
    string Cursor,
    bool HasMore);

public sealed record SyncRow(
    Guid Id,
    IReadOnlyDictionary<string, JsonElement> Fields,
    IReadOnlyDictionary<string, string> Clocks);

public sealed class PullChangesHandler
    : IQueryHandler<PullChangesQuery, Result<SyncPage>>
{
    public ValueTask<Result<SyncPage>> Handle(PullChangesQuery query, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
