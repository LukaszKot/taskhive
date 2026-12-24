using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using TaskHive.IntegrationTests.Sync;
using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.IntegrationTests.Inbox;

public class InboxTests(SyncDatabaseFixture fixture) : IClassFixture<SyncDatabaseFixture>
{
    private readonly SpaceId _space = new(Guid.NewGuid());

    private readonly string _messageId = Guid.NewGuid().ToString();

    private Inbox<SyncTestDbContext> Inbox => new(
        fixture.Services.GetRequiredService<IServiceScopeFactory>(),
        fixture.Clock,
        NullLogger<Inbox<SyncTestDbContext>>.Instance);

    [Fact]
    public async Task A_message_is_handled_once_per_handler()
    {
        var runs = new List<string>();

        await Inbox.HandleOnceAsync(_messageId, "First", AddNote("first", runs), TestContext.Current.CancellationToken);
        await Inbox.HandleOnceAsync(_messageId, "First", AddNote("first again", runs), TestContext.Current.CancellationToken);
        await Inbox.HandleOnceAsync(_messageId, "Second", AddNote("second", runs), TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], runs);
        Assert.Equal(["first", "second"], await NoteTitlesAsync());
        Assert.Equal(2, await InboxRowsAsync());
    }

    [Fact]
    public async Task A_failing_handler_keeps_none_of_its_changes_and_runs_again()
    {
        var runs = new List<string>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Inbox.HandleOnceAsync(
            _messageId,
            "Handler",
            async (provider, cancellationToken) =>
            {
                await AddNote("failed", runs)(provider, cancellationToken);
                throw new InvalidOperationException("The handler failed after saving.");
            },
            TestContext.Current.CancellationToken));

        Assert.Empty(await NoteTitlesAsync());
        Assert.Equal(0, await InboxRowsAsync());

        await Inbox.HandleOnceAsync(_messageId, "Handler", AddNote("retried", runs), TestContext.Current.CancellationToken);

        Assert.Equal(["retried"], await NoteTitlesAsync());
        Assert.Equal(1, await InboxRowsAsync());
    }

    [Fact]
    public async Task Copies_handled_at_the_same_time_change_the_data_once()
    {
        var runs = new List<string>();
        var inside = 0;
        var bothInside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> HandleCopyAsync(string title)
        {
            try
            {
                await Inbox.HandleOnceAsync(
                    _messageId,
                    "Handler",
                    async (provider, cancellationToken) =>
                    {
                        await AddNote(title, runs)(provider, cancellationToken);
                        if (Interlocked.Increment(ref inside) == 2)
                        {
                            bothInside.SetResult();
                        }

                        await bothInside.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
                    },
                    TestContext.Current.CancellationToken);

                return true;
            }
            catch (DbUpdateException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(HandleCopyAsync("copy 1"), HandleCopyAsync("copy 2"));

        Assert.Equal(1, results.Count(succeeded => succeeded));
        Assert.Single(await NoteTitlesAsync());
        Assert.Equal(1, await InboxRowsAsync());
    }

    private Func<IServiceProvider, CancellationToken, Task> AddNote(string title, List<string> runs) =>
        async (provider, cancellationToken) =>
        {
            lock (runs)
            {
                runs.Add(title);
            }

            provider.GetRequiredService<SpaceContext>().Enter(_space);
            var context = provider.GetRequiredService<SyncTestDbContext>();
            context.Notes.Add(new TestNote(new TestNoteId(Guid.NewGuid())) { Title = title });
            await context.SaveChangesAsync(cancellationToken);
        };

    private async Task<List<string>> NoteTitlesAsync()
    {
        await using var scope = fixture.ScopeFor(_space);

        return await scope.ServiceProvider.GetRequiredService<SyncTestDbContext>().Notes
            .Select(note => note.Title)
            .OrderBy(title => title)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> InboxRowsAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<SyncTestDbContext>().Set<InboxMessage>()
            .CountAsync(row => row.MessageId == _messageId, TestContext.Current.CancellationToken);
    }
}
