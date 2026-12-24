using System.Linq.Expressions;
using System.Reflection;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.Persistence;

public abstract class SpaceScopedDbContext(DbContextOptions options, SpaceContext spaceContext) : DbContext(options), IUnitOfWork
{
    public const string SpaceFilter = "Space";

    public const string NotDeletedFilter = "NotDeleted";

    public const string ChangeSeq = "ChangeSeq";

    private static readonly PropertyInfo CurrentSpaceIdProperty =
        typeof(SpaceScopedDbContext).GetProperty(nameof(CurrentSpaceId), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private SpaceId CurrentSpaceId => spaceContext.SpaceId ?? default;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ScopeChangesToCurrentSpace();

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ScopeChangesToCurrentSpace();

        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.IgnoreAny<IDomainEvent>();
        configurationBuilder.Properties<SpaceId>().HaveConversion<SpaceIdConverter>();
        configurationBuilder.Properties<UserProfileId>().HaveConversion<UserProfileIdConverter>();
        configurationBuilder.Properties<Colour>().HaveConversion<ColourConverter>();
        configurationBuilder.Properties<FieldClocks>().HaveConversion<FieldClocksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var spaceScopedTypes = modelBuilder.Model.GetEntityTypes()
            .Where(type => type.BaseType is null && typeof(ISpaceScoped).IsAssignableFrom(type.ClrType))
            .Select(type => type.ClrType)
            .ToList();

        foreach (var type in spaceScopedTypes)
        {
            var entity = Expression.Parameter(type, "entity");
            var filter = Expression.Lambda(
                Expression.Equal(
                    Expression.Property(entity, nameof(ISpaceScoped.SpaceId)),
                    Expression.Property(Expression.Constant(this), CurrentSpaceIdProperty)),
                entity);

            modelBuilder.Entity(type).HasQueryFilter(SpaceFilter, filter);
        }

        foreach (var type in spaceScopedTypes.Where(type => typeof(ISynced).IsAssignableFrom(type)))
        {
            var builder = modelBuilder.Entity(type);
            builder.Property<ulong>(ChangeSeq).IsRowVersion();
            builder.HasIndex(nameof(ISynced.SpaceId), ChangeSeq);

            var entity = Expression.Parameter(type, "entity");
            builder.HasQueryFilter(
                NotDeletedFilter,
                Expression.Lambda(Expression.Not(Expression.Property(entity, nameof(ISynced.IsDeleted))), entity));
        }

        var outbox = modelBuilder.Entity<OutboxMessage>();
        outbox.ToTable("OutboxMessages");
        outbox.Property(message => message.Type).HasMaxLength(200);
        outbox.HasIndex(message => message.PublishAt).HasFilter("[SentAt] IS NULL");

        var inbox = modelBuilder.Entity<InboxMessage>();
        inbox.ToTable("InboxMessages");
        inbox.HasKey(message => new { message.MessageId, message.Handler });
        inbox.Property(message => message.MessageId).HasMaxLength(128);
        inbox.Property(message => message.Handler).HasMaxLength(200);
    }

    private void ScopeChangesToCurrentSpace()
    {
        foreach (var entry in ChangeTracker.Entries<ISpaceScoped>())
        {
            var spaceId = entry.Property(entity => entity.SpaceId);

            switch (entry.State)
            {
                case EntityState.Added:
                    spaceId.CurrentValue = spaceContext.SpaceId
                        ?? throw new InvalidOperationException($"Cannot add a {entry.Metadata.DisplayName()} outside a space.");
                    break;
                case EntityState.Modified or EntityState.Deleted
                    when spaceId.OriginalValue != spaceContext.SpaceId || spaceId.CurrentValue != spaceContext.SpaceId:
                    throw new InvalidOperationException($"Cannot change a {entry.Metadata.DisplayName()} of another space.");
            }
        }
    }
}
