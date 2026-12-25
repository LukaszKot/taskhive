using System.Linq.Expressions;
using System.Text.Json;

using TaskHive.SharedKernel.Results;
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

    private readonly Dictionary<string, Func<TEntity, JsonElement>> _readOnlyFields = [];

    public string Name => name;

    public IReadOnlyDictionary<string, SyncField> Fields => _fields;

    public IReadOnlyDictionary<string, Func<TEntity, JsonElement>> ReadOnlyFields => _readOnlyFields;

    public Func<Guid, Expression<Func<TEntity, bool>>>? ProjectFilter { get; private set; }

    public SyncTableDefinition<TEntity, TId> Field<TValue>(string field, Func<TEntity, TValue> get, Action<TEntity, TValue> set) =>
        Field<TValue, TValue>(field, get, value => value, Result<TValue>.Success, set);

    public SyncTableDefinition<TEntity, TId> Field<TValue, TWire>(
        string field,
        Func<TEntity, TValue> get,
        Func<TValue, TWire> toWire,
        Func<TWire, Result<TValue>> parse,
        Action<TEntity, TValue> set)
    {
        _fields.Add(field, new SyncField(
            entity => get(entity),
            entity => JsonSerializer.SerializeToElement(toWire(get(entity)), JsonSerializerOptions.Web),
            value => Parse(field, value, parse),
            (entity, value) => set(entity, (TValue)value!)));

        return this;
    }

    public SyncTableDefinition<TEntity, TId> ReadOnly<TValue>(string field, Func<TEntity, TValue> get)
    {
        _readOnlyFields.Add(field, entity => JsonSerializer.SerializeToElement(get(entity), JsonSerializerOptions.Web));

        return this;
    }

    public SyncTableDefinition<TEntity, TId> InProject(Func<Guid, Expression<Func<TEntity, bool>>> inProject)
    {
        ProjectFilter = inProject;

        return this;
    }

    internal TId ToId(Guid id) => toId(id);

    internal Guid IdOf(TEntity entity) => idOf(entity);

    internal TEntity Create(Guid id) => create(toId(id));

    private static Result<object?> Parse<TValue, TWire>(string field, JsonElement value, Func<TWire, Result<TValue>> parse)
    {
        try
        {
            return parse(JsonSerializer.Deserialize<TWire>(value, JsonSerializerOptions.Web)!)
                .OnSuccess(parsed => Result<object?>.Success(parsed));
        }
        catch (JsonException)
        {
            return Error.Validation($"The value of field '{field}' is not valid.");
        }
    }

    public sealed record SyncField(
        Func<TEntity, object?> Get,
        Func<TEntity, JsonElement> Read,
        Func<JsonElement, Result<object?>> Convert,
        Action<TEntity, object?> Write);
}
