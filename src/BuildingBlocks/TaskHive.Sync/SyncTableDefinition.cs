using System.Text.Json;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public sealed class SyncTableDefinition<TEntity, TId>(
    string name,
    Func<Guid, TId> toId,
    Func<TEntity, Guid> idOf,
    Func<TId, TEntity> create)
    where TEntity : class, ISynced
    where TId : struct
{
    private readonly Dictionary<string, SyncField> _fields = [];

    public string Name => name;

    public IReadOnlyDictionary<string, SyncField> Fields => _fields;

    public SyncTableDefinition<TEntity, TId> Field<TValue>(string field, Func<TEntity, TValue> get, Action<TEntity, TValue> set)
    {
        _fields.Add(field, new SyncField(
            entity => JsonSerializer.SerializeToElement(get(entity), JsonSerializerOptions.Web),
            value => JsonSerializer.Deserialize<TValue>(value, JsonSerializerOptions.Web),
            (entity, value) => set(entity, (TValue)value!)));

        return this;
    }

    internal TId ToId(Guid id) => toId(id);

    internal Guid IdOf(TEntity entity) => idOf(entity);

    internal TEntity Create(Guid id) => create(toId(id));

    public sealed record SyncField(
        Func<TEntity, JsonElement> Read,
        Func<JsonElement, object?> Convert,
        Action<TEntity, object?> Write);
}
