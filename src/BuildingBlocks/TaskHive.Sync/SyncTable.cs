using System.Buffers.Binary;
using System.Linq.Expressions;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

internal sealed class SyncTable<TContext, TEntity, TId>(
    TContext context,
    SyncTableDefinition<TEntity, TId> definition,
    ISyncRules<TEntity> rules,
    SpaceContext spaceContext,
    SyncOptions options) : ISyncTable
    where TContext : DbContext
    where TEntity : class, ISynced
    where TId : struct
{
    public string Name => definition.Name;

    private SyncCaller Caller => new(
        spaceContext.SpaceId ?? throw new InvalidOperationException("Sync needs a space."),
        spaceContext.MemberId ?? throw new InvalidOperationException("Sync needs a member."));

    public async Task<ulong> MinActiveChangeSeqAsync(CancellationToken cancellationToken)
    {
        var minActive = await context.Database
            .SqlQueryRaw<byte[]>("SELECT MIN_ACTIVE_ROWVERSION() AS [Value]")
            .SingleAsync(cancellationToken);

        return BinaryPrimitives.ReadUInt64BigEndian(minActive);
    }

    public Task<IReadOnlyList<SyncChange>> ReadChangesAsync(ulong after, ulong before, int take, CancellationToken cancellationToken) =>
        ReadAsync(
            context.Set<TEntity>().IgnoreQueryFilters([SpaceScopedDbContext.NotDeletedFilter]),
            after,
            before,
            take,
            cancellationToken);

    public async Task<IReadOnlyList<SyncChange>> ReadProjectAsync(
        Guid projectId,
        ulong after,
        ulong before,
        int take,
        CancellationToken cancellationToken) =>
        definition.ProjectFilter is { } inProject
            ? await ReadAsync(
                context.Set<TEntity>().Where(inProject(projectId)).Where(rules.VisibleTo(Caller)),
                after,
                before,
                take,
                cancellationToken)
            : [];

    public async Task<Result> ApplyAsync(SyncMutation mutation, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var values = Parse(mutation);
        if (!values.IsSuccess)
        {
            return values;
        }

        var stored = await FindAsync(mutation.Id, cancellationToken);
        if (stored is { IsDeleted: true } || (stored is null && !SyncMerge.CreatesRow(mutation)))
        {
            return Result.Success();
        }

        if (stored is null && await ExistsInAnotherSpaceAsync(mutation.Id, cancellationToken))
        {
            return Error.Conflict("The ID is already in use.");
        }

        var entity = stored ?? definition.Create(mutation.Id);
        var newer = NewerFields(entity, mutation, values.Value, now);
        var changes = newer.Where(field => !Equals(definition.Fields[field.Key].Get(entity), field.Value.Value)).ToDictionary();
        SyncWrite<TEntity> WriteOf(IReadOnlyDictionary<string, SyncWriteField> fields) =>
            new(entity, Caller, now, stored is null, mutation.Delete is not null, fields);

        var write = WriteOf(changes);
        var result = await rules.CanApplyAsync(write, cancellationToken);
        var mayRestamp = changes.Count == newer.Count
            || (result.IsSuccess && (await rules.CanApplyAsync(WriteOf(newer), cancellationToken)).IsSuccess);
        var merged = mayRestamp || mutation.Fields is null
            ? mutation
            : mutation with { Fields = mutation.Fields.Where(field => changes.ContainsKey(field.Key)).ToDictionary() };

        return await result.OnSuccessAsync(async () =>
        {
            if (stored is null)
            {
                context.Add(entity);
            }

            SyncMerge.Apply(new EntityTarget(entity, definition, values.Value), merged, now, options.MaxClockSkew);
            await rules.AppliedAsync(write, cancellationToken);
        });
    }

    private static SyncChangeKind KindOf(ReadRow row) => row switch
    {
        { Entity.IsDeleted: true } => SyncChangeKind.Deleted,
        { IsVisible: false } => SyncChangeKind.Removed,
        _ => SyncChangeKind.Changed,
    };

    private static Expression<Func<TEntity, ReadRow>> ToReadRow(Expression<Func<TEntity, bool>> isVisible)
    {
        Expression<Func<TEntity, bool, ReadRow>> row = (entity, visible) =>
            new ReadRow(entity, EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq), visible);
        var entity = isVisible.Parameters[0];
        var body = new ReplacingExpressionVisitor(row.Parameters.ToArray<Expression>(), [entity, isVisible.Body]).Visit(row.Body);

        return Expression.Lambda<Func<TEntity, ReadRow>>(body, entity);
    }

    private async Task<IReadOnlyList<SyncChange>> ReadAsync(
        IQueryable<TEntity> entities,
        ulong after,
        ulong before,
        int take,
        CancellationToken cancellationToken)
    {
        var rows = await entities
            .AsNoTracking()
            .Where(entity => EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq) > after
                && EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq) < before)
            .OrderBy(entity => EF.Property<ulong>(entity, SpaceScopedDbContext.ChangeSeq))
            .Take(take)
            .Select(ToReadRow(rules.VisibleTo(Caller)))
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new SyncChange(Name, row.ChangeSeq, KindOf(row), ToRow(row.Entity)))];
    }

    private Result<Dictionary<string, object?>> Parse(SyncMutation mutation)
    {
        var values = new Dictionary<string, object?>();
        foreach (var (name, change) in mutation.Fields ?? new Dictionary<string, SyncFieldChange>())
        {
            if (definition.ReadOnlyFields.ContainsKey(name))
            {
                return Error.Validation($"Field '{name}' is read-only.");
            }

            if (!definition.Fields.TryGetValue(name, out var field))
            {
                return Error.Validation($"Table '{Name}' has no field '{name}'.");
            }

            var value = field.Convert(change.Value);
            if (!value.IsSuccess)
            {
                return value.Error!;
            }

            values.Add(name, value.Value);
        }

        return values;
    }

    private Dictionary<string, SyncWriteField> NewerFields(
        TEntity entity,
        SyncMutation mutation,
        Dictionary<string, object?> values,
        DateTimeOffset now)
    {
        var newer = new Dictionary<string, SyncWriteField>();
        foreach (var (name, change) in mutation.Fields ?? new Dictionary<string, SyncFieldChange>())
        {
            var stamp = Hlc.Parse(change.Stamp).Clamp(now, options.MaxClockSkew);
            if (entity.FieldClocks.Of(name) is not { } storedStamp || stamp > storedStamp)
            {
                newer.Add(name, new SyncWriteField(values[name], stamp));
            }
        }

        return newer;
    }

    private async Task<TEntity?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<TEntity>().Local.FirstOrDefault(entity => definition.IdOf(entity) == id)
            ?? await context.Set<TEntity>()
                .IgnoreQueryFilters([SpaceScopedDbContext.NotDeletedFilter])
                .SingleOrDefaultAsync(ById(id), cancellationToken);

    private Task<bool> ExistsInAnotherSpaceAsync(Guid id, CancellationToken cancellationToken) =>
        context.Set<TEntity>()
            .IgnoreQueryFilters([SpaceScopedDbContext.SpaceFilter, SpaceScopedDbContext.NotDeletedFilter])
            .AnyAsync(ById(id), cancellationToken);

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
        definition.Fields.Select(field => KeyValuePair.Create(field.Key, field.Value.Read(entity)))
            .Concat(definition.ReadOnlyFields.Select(field => KeyValuePair.Create(field.Key, field.Value(entity))))
            .ToDictionary(),
        entity.FieldClocks.Fields.ToDictionary(field => field.Key, field => field.Value.ToString()));

    private sealed record ReadRow(TEntity Entity, ulong ChangeSeq, bool IsVisible);

    private sealed class EntityTarget(
        TEntity entity,
        SyncTableDefinition<TEntity, TId> definition,
        IReadOnlyDictionary<string, object?> values) : IMergeTarget
    {
        public bool IsDeleted => entity.IsDeleted;

        public Hlc? ClockOf(string field) => entity.FieldClocks.Of(field);

        public void Set(string field, JsonElement value, Hlc stamp)
        {
            definition.Fields[field].Write(entity, values[field]);
            entity.Stamp(field, stamp);
        }

        public void Delete(DateTimeOffset at) => entity.MarkDeleted(at);
    }
}
