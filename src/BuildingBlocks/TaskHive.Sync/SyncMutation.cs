using System.Text.Json;

namespace TaskHive.Sync;

public sealed record SyncFieldChange(JsonElement Value, string Stamp);

public sealed record SyncMutation(
    Guid MutationId,
    string Table,
    Guid Id,
    IReadOnlyDictionary<string, SyncFieldChange>? Fields,
    string? Delete);
