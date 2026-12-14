using System.Buffers.Binary;
using System.Linq.Expressions;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

internal sealed class SyncTable<TContext, TEntity, TId>(TContext context, SyncTableDefinition<TEntity, TId> definition) : ISyncTable
    where TContext : DbContext
    where TEntity : class, ISynced
    where TId : struct
{
    public string Name => definition.Name;

    public string? Validate(SyncMutation mutation)
    {
        foreach (var (name, change) in mutation.Fields ?? new Dictionary<string, SyncFieldChange>())
        {
            if (!definition.Fields.TryGetValue(name, out var field))
            {
                return $"Table '{Name}' has no field '{name}'.";
            }

            try
            {
                field.Convert(change.Value);
            }
            catch (JsonException)
            {
                return $"The value of field '{name}' is not valid.";
            }
        }

        return null;
    }

    public async Task<ulong> MinActiveChangeSeqAsync(CancellationToken cancellationToken)
    {
        var minActive = await context.Database
            .SqlQueryRaw<byte[]>("SELECT MIN_ACTIVE_ROWVERSION() AS [Value]")
            .SingleAsync(cancellationToken);

        return BinaryPrimitives.ReadUInt64BigEndian(minActive);
    }

    public async Task<IReadOnlyList<SyncChange>> ReadChangesAsync(ulong after, ulong before, int take, CancellationToken cancellationToken)
    {
        var rows = await context.Set<TEntity>()
            .IgnoreQueryFilters([SpaceScopedDbContext.NotDeletedFilter])
            .AsNoTracking()
            .Where(entity => EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq) > after
                && EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq) < before)
            .OrderBy(entity => EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq))
            .Take(take)
            .Select(entity => new { Entity = entity, ChangeSeq = EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq) })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new SyncChange(Name, row.ChangeSeq, row.Entity.IsDeleted, ToRow(row.Entity)))];
    }

    public async Task<IMergeTarget?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var entity = context.Set<TEntity>().Local.FirstOrDefault(entity => definition.IdOf(entity) == id)
            ?? await context.Set<TEntity>()
                .IgnoreQueryFilters([SpaceScopedDbContext.NotDeletedFilter])
                .SingleOrDefaultAsync(ById(id), cancellationToken);

        return entity is null ? null : new EntityTarget(entity, definition);
    }

    public Task<bool> ExistsInAnotherSpaceAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<TEntity>()
            .IgnoreQueryFilters([SpaceScopedDbContext.SpaceFilter, SpaceScopedDbContext.NotDeletedFilter])
            .AnyAsync(ById(id), cancellationToken);

    public IMergeTarget Add(Guid id)
    {
        var entity = definition.Create(id);
        context.Add(entity);

        return new EntityTarget(entity, definition);
    }

    private Expression<Func<TEntity, bool>> ById(Guid id)
    {
        var key = definition.ToId(id);
        var keyName = context.Model.FindEntityType(typeof(TEntity))!.FindPrimaryKey()!.Properties.Single().Name;
        Expression<Func<TId>> keyValue = () => key;

        var entity = Expression.Parameter(typeof(TEntity), "entity");
        var keyProperty = Expression.Call(typeof(EF), nameof(EF.Property), [typeof(TId)], entity, Expression.Constant(keyName));

        return Expression.Lambda<Func<TEntity, bool>>(Expression.Equal(keyProperty, keyValue.Body), entity);
    }

    private SyncRow ToRow(TEntity entity) => new(
        definition.IdOf(entity),
        definition.Fields.ToDictionary(field => field.Key, field => field.Value.Read(entity)),
        entity.FieldClocks.Fields.ToDictionary(field => field.Key, field => field.Value.ToString()));

    private sealed class EntityTarget(TEntity entity, SyncTableDefinition<TEntity, TId> definition) : IMergeTarget
    {
        public bool IsDeleted => entity.IsDeleted;

        public Hlc? ClockOf(string field) => entity.FieldClocks.Of(field);

        public void Set(string field, JsonElement value, Hlc stamp)
        {
            var definitionField = definition.Fields[field];
            definitionField.Write(entity, definitionField.Convert(value));
            entity.Stamp(field, stamp);
        }

        public void Delete(DateTimeOffset at) => entity.MarkDeleted(at);
    }
}
