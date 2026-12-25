using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.SharedKernel.Domain;
using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;

namespace TaskHive.IntegrationTests.Sync;

public sealed class SyncTestDbContext(DbContextOptions<SyncTestDbContext> options, SpaceContext spaceContext)
    : SpaceScopedDbContext(options, spaceContext)
{
    public DbSet<TestNote> Notes => Set<TestNote>();

    public DbSet<TestTag> Tags => Set<TestTag>();

    public DbSet<TestCard> Cards => Set<TestCard>();

    public DbSet<TestOrder> Orders => Set<TestOrder>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("synctest");
        modelBuilder.Entity<TestNote>().Property(note => note.Id).HasConversion(id => id.Value, value => new TestNoteId(value));
        modelBuilder.Entity<TestTag>().Property(tag => tag.Id).HasConversion(id => id.Value, value => new TestTagId(value));
        modelBuilder.Entity<TestCard>().Property(card => card.Id).HasConversion(id => id.Value, value => new TestCardId(value));

        base.OnModelCreating(modelBuilder);
    }
}

public readonly record struct TestNoteId(Guid Value);

public readonly record struct TestTagId(Guid Value);

public readonly record struct TestCardId(Guid Value);

public abstract class TestSyncedEntity : ISynced
{
    public SpaceId SpaceId { get; private set; }

    public FieldClocks FieldClocks { get; private set; } = FieldClocks.Empty;

    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public void Stamp(string field, Hlc stamp) => FieldClocks = FieldClocks.With(field, stamp);

    public void MarkDeleted(DateTimeOffset at)
    {
        IsDeleted = true;
        DeletedAt = at;
    }
}

public sealed class TestNote(TestNoteId id) : TestSyncedEntity
{
    public static readonly SyncTableDefinition<TestNote, TestNoteId> Sync =
        new SyncTableDefinition<TestNote, TestNoteId>("notes", id => new TestNoteId(id), note => note.Id.Value, id => new TestNote(id))
            .Field("title", note => note.Title, (note, value) => note.Title = value)
            .Field("body", note => note.Body, (note, value) => note.Body = value)
            .Field("due", note => note.Due, (note, value) => note.Due = value);

    public TestNoteId Id { get; private set; } = id;

    public string Title { get; set; } = "";

    public string? Body { get; set; }

    public DateOnly? Due { get; set; }
}

public sealed class TestTag(TestTagId id) : TestSyncedEntity
{
    public static readonly SyncTableDefinition<TestTag, TestTagId> Sync =
        new SyncTableDefinition<TestTag, TestTagId>("tags", id => new TestTagId(id), tag => tag.Id.Value, id => new TestTag(id))
            .Field("name", tag => tag.Name, (tag, value) => tag.Name = value);

    public TestTagId Id { get; private set; } = id;

    public string Name { get; set; } = "";
}

public sealed class TestCard(TestCardId id) : TestSyncedEntity
{
    public static readonly SyncTableDefinition<TestCard, TestCardId> Sync =
        new SyncTableDefinition<TestCard, TestCardId>("cards", id => new TestCardId(id), card => card.Id.Value, id => new TestCard(id))
            .Field("title", card => card.Title, (card, value) => card.Title = value)
            .Field("owner", card => card.Owner, (card, value) => card.Owner = value)
            .Field("shared", card => card.Shared, (card, value) => card.Shared = value)
            .Field("project", card => card.Project, (card, value) => card.Project = value)
            .ReadOnly("titleLength", card => card.Title.Length)
            .InProject(project => card => card.Project == project);

    public TestCardId Id { get; private set; } = id;

    public string Title { get; set; } = "";

    public UserProfileId Owner { get; set; }

    public bool Shared { get; set; }

    public Guid? Project { get; set; }
}

public sealed class TestCardRules(SyncTestDbContext context) : ISyncRules<TestCard>
{
    public Expression<Func<TestCard, bool>> VisibleTo(SyncCaller caller) =>
        card => card.Owner == caller.MemberId || card.Shared;

    public Task<Result> CanApplyAsync(SyncWrite<TestCard> write, CancellationToken cancellationToken)
    {
        var owner = write.ValueAfter("owner", write.Entity.Owner);
        var allowed = owner == write.Caller.MemberId || !(write.IsDelete || write.HasChangesTo("title", "shared"));

        return Task.FromResult(allowed ? Result.Success() : Error.Forbidden("Only the owner can change a card."));
    }

    public Task AppliedAsync(SyncWrite<TestCard> write, CancellationToken cancellationToken)
    {
        if (write.IsNew)
        {
            context.Tags.Add(new TestTag(new TestTagId(Guid.CreateVersion7())) { Name = write.Entity.Title });
        }

        return Task.CompletedTask;
    }
}

public sealed class TestOrder(Guid id) : AggregateRoot
{
    public Guid Id { get; private set; } = id;

    public int Shipments { get; private set; }

    public void Ship()
    {
        Shipments++;
        Raise(new TestOrderShipped(Id));
    }

    public void Recount()
    {
        Shipments = 0;
        Raise(new TestOrderRecounted(Id));
    }
}

public sealed record TestOrderShipped(Guid OrderId) : IDomainEvent;

public sealed record TestOrderRecounted(Guid OrderId) : IDomainEvent;

public sealed record TestOrderSent(Guid OrderId) : IIntegrationEvent;

public sealed class TestOrderEventProcessor : IDomainEventProcessor<TestOrder>
{
    public IEnumerable<IIntegrationEvent> Process(IDomainEvent domainEvent) => domainEvent switch
    {
        TestOrderShipped shipped => [new TestOrderSent(shipped.OrderId)],
        _ => [],
    };
}
