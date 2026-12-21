using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.IntegrationTests.Sync;
using TaskHive.Persistence;
using TaskHive.SharedKernel.Messaging;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.IntegrationTests.Outbox;

public class OutboxTests(SyncDatabaseFixture fixture) : IClassFixture<SyncDatabaseFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 9, 0, 0, TimeSpan.Zero);

    private readonly SpaceId _space = new(Guid.NewGuid());

    [Fact]
    public async Task A_change_and_its_outbox_message_are_saved_together()
    {
        var note = new TestNote(new TestNoteId(Guid.NewGuid())) { Title = "Call bank" };
        var message = OutboxMessage.Create(new NoteCreated(note.Id.Value), Now.AddHours(1));

        await using (var scope = fixture.ScopeFor(_space))
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Notes.Add(note);
            context.Set<OutboxMessage>().Add(message);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var check = fixture.ScopeFor(_space);
        var saved = check.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        Assert.True(await saved.Notes.AnyAsync(row => row.Id == note.Id, TestContext.Current.CancellationToken));
        var row = await saved.Set<OutboxMessage>().SingleAsync(row => row.Id == message.Id, TestContext.Current.CancellationToken);
        Assert.Equal(nameof(NoteCreated), row.Type);
        Assert.Equal(message.Payload, row.Payload);
        Assert.Equal(Now.AddHours(1), row.PublishAt);
        Assert.Null(row.SentAt);
    }

    [Fact]
    public async Task A_failed_save_keeps_neither_the_change_nor_the_outbox_message()
    {
        var existing = new TestNoteId(Guid.NewGuid());
        await using (var scope = fixture.ScopeFor(_space))
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Notes.Add(new TestNote(existing));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        var added = new TestNote(new TestNoteId(Guid.NewGuid()));
        var message = OutboxMessage.Create(new NoteCreated(added.Id.Value), Now);
        await using (var scope = fixture.ScopeFor(_space))
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Notes.Add(added);
            context.Notes.Add(new TestNote(existing));
            context.Set<OutboxMessage>().Add(message);

            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
        }

        await using var check = fixture.ScopeFor(_space);
        var saved = check.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        Assert.False(await saved.Notes.AnyAsync(row => row.Id == added.Id, TestContext.Current.CancellationToken));
        Assert.False(await saved.Set<OutboxMessage>().AnyAsync(row => row.Id == message.Id, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_store_returns_unsent_messages_by_publish_time_and_marks_them_sent()
    {
        var later = OutboxMessage.Create(new NoteCreated(Guid.NewGuid()), Now.AddDays(2));
        var sooner = OutboxMessage.Create(new NoteCreated(Guid.NewGuid()), Now.AddDays(1));
        var alreadySent = OutboxMessage.Create(new NoteCreated(Guid.NewGuid()), Now);
        alreadySent.MarkSent(Now);
        var ours = new[] { later.Id, sooner.Id, alreadySent.Id };

        await using (var scope = fixture.ScopeFor(_space))
        {
            var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
            context.Set<OutboxMessage>().AddRange(later, sooner, alreadySent);
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var store = new OutboxStore<SyncTestDbContext>(scope.ServiceProvider.GetRequiredService<SyncTestDbContext>());

            var unsent = (await store.GetUnsentAsync(1000, TestContext.Current.CancellationToken)).Where(message => ours.Contains(message.Id)).ToList();

            Assert.Equal([sooner.Id, later.Id], unsent.Select(message => message.Id));
            await store.MarkSentAsync(unsent[0], Now.AddMinutes(5), TestContext.Current.CancellationToken);
        }

        await using var check = fixture.Services.CreateAsyncScope();
        var saved = check.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        Assert.Equal(Now.AddMinutes(5), (await saved.Set<OutboxMessage>().SingleAsync(row => row.Id == sooner.Id, TestContext.Current.CancellationToken)).SentAt);
        Assert.Null((await saved.Set<OutboxMessage>().SingleAsync(row => row.Id == later.Id, TestContext.Current.CancellationToken)).SentAt);
    }

    private sealed record NoteCreated(Guid NoteId) : IIntegrationEvent;
}
