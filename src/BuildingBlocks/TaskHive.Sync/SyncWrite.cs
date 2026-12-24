using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public sealed class SyncWrite<TEntity>(
    TEntity entity,
    SyncCaller caller,
    DateTimeOffset now,
    bool isNew,
    bool isDelete,
    IReadOnlyDictionary<string, SyncWriteField> changes)
    where TEntity : class, ISynced
{
    public TEntity Entity => entity;

    public SyncCaller Caller => caller;

    public DateTimeOffset Now => now;

    public bool IsNew => isNew;

    public bool IsDelete => isDelete;

    public bool HasChangesTo(params IEnumerable<string> fields) => fields.Any(changes.ContainsKey);

    public TValue ValueAfter<TValue>(string field, TValue current) =>
        changes.TryGetValue(field, out var change) ? (TValue)change.Value! : current;

    public Hlc StampOf(string field) => changes[field].Stamp;
}

public sealed record SyncWriteField(object? Value, Hlc Stamp);
