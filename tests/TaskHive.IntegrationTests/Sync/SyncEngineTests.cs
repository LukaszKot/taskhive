using System.Text.Json;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;

namespace TaskHive.IntegrationTests.Sync;

public class SyncEngineTests(SyncDatabaseFixture fixture) : IClassFixture<SyncDatabaseFixture>
{
    private const string At0900 = "001797238800000:00000:phone";
    private const string At0901 = "001797238860000:00000:phone";
    private const string At0905 = "001797239100000:00000:web";
    private const string At0910 = "001797239400000:00000:phone";
    private const string At1100 = "001797246000000:00000:phone";

    private readonly SpaceId _space = new(Guid.NewGuid());

    [Fact]
    public async Task Edits_to_different_fields_by_two_offline_clients_both_survive()
    {
        var note = Guid.NewGuid();
        await PushAsync(Create(note, ("title", "Call bank", At0900)));

        await PushAsync(Edit(note, ("due", "2026-12-18", At0905)));
        await PushAsync(Edit(note, ("title", "Call the bank", At0901)));

        var row = await PulledNoteAsync(note);
        Assert.Equal("Call the bank", row.Fields["title"].GetString());
        Assert.Equal("2026-12-18", row.Fields["due"].GetString());
    }

    [Fact]
    public async Task Edits_to_the_same_field_keep_the_later_one_in_either_order()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await PushAsync(Create(first, ("title", "Original", At0900)), Create(second, ("title", "Original", At0900)));

        await PushAsync(Edit(first, ("title", "Later", At0910)));
        await PushAsync(Edit(first, ("title", "Earlier", At0905)));
        await PushAsync(Edit(second, ("title", "Earlier", At0905)));
        await PushAsync(Edit(second, ("title", "Later", At0910)));

        Assert.Equal("Later", (await PulledNoteAsync(first)).Fields["title"].GetString());
        Assert.Equal("Later", (await PulledNoteAsync(second)).Fields["title"].GetString());
        Assert.Equal(At0910, (await PulledNoteAsync(first)).Clocks["title"]);
    }

    [Fact]
    public async Task A_delete_wins_over_an_edit_in_either_order()
    {
        var editedFirst = Guid.NewGuid();
        var deletedFirst = Guid.NewGuid();
        await PushAsync(Create(editedFirst, ("title", "A", At0900)), Create(deletedFirst, ("title", "B", At0900)));

        await PushAsync(Edit(editedFirst, ("title", "A2", At0910)));
        await PushAsync(Delete(editedFirst, At0905));
        await PushAsync(Delete(deletedFirst, At0905));
        await PushAsync(Edit(deletedFirst, ("title", "B2", At0910)));

        var page = await PullAllAsync();
        Assert.Contains(editedFirst, page.Tombstones["notes"]);
        Assert.Contains(deletedFirst, page.Tombstones["notes"]);
        Assert.DoesNotContain(page.Changes.GetValueOrDefault("notes", []), row => row.Id == editedFirst || row.Id == deletedFirst);

        await using var scope = fixture.ScopeFor(_space);
        var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        Assert.False(await context.Notes.AnyAsync(TestContext.Current.CancellationToken));
        var tombstone = await context.Notes.IgnoreQueryFilters([SpaceScopedDbContext.NotDeletedFilter])
            .SingleAsync(n => n.Id == new TestNoteId(deletedFirst), TestContext.Current.CancellationToken);
        Assert.Equal("B", tombstone.Title);
        Assert.Equal(fixture.Clock.Now, tombstone.DeletedAt);
    }

    [Fact]
    public async Task Replaying_the_same_push_changes_nothing()
    {
        var note = Guid.NewGuid();
        var batch = new[]
        {
            Create(note, ("title", "Call bank", At0900), ("body", "Fees", At0900)),
            Edit(note, ("title", "Call the bank", At0905)),
        };
        await PushAsync(batch);
        var before = await ChangeSeqOfAsync(note);

        var replay = await PushAsync(batch);

        Assert.All(replay.Results, result => Assert.Equal(SyncMutationResult.Accepted, result.Status));
        Assert.Equal(before, await ChangeSeqOfAsync(note));
        var row = await PulledNoteAsync(note);
        Assert.Equal("Call the bank", row.Fields["title"].GetString());
        Assert.Equal("Fees", row.Fields["body"].GetString());
    }

    [Fact]
    public async Task Rows_added_by_two_clients_never_conflict()
    {
        var fromPhone = Guid.NewGuid();
        var fromWeb = Guid.NewGuid();

        var phone = await PushAsync(Create(fromPhone, ("name", "home", At0900)) with { Table = "tags" });
        var web = await PushAsync(Create(fromWeb, ("name", "home", At0900.Replace("phone", "web"))) with { Table = "tags" });

        Assert.Equal(SyncMutationResult.Accepted, Assert.Single(phone.Results).Status);
        Assert.Equal(SyncMutationResult.Accepted, Assert.Single(web.Results).Status);
        var tags = (await PullAllAsync()).Changes["tags"];
        Assert.Equal(new[] { fromPhone, fromWeb }.Order(), tags.Select(t => t.Id).Order());
    }

    [Fact]
    public async Task Pull_pages_through_every_table_in_change_order()
    {
        var notes = Enumerable.Range(0, 4).Select(_ => Guid.NewGuid()).ToArray();
        var tag = Guid.NewGuid();
        await PushAsync(Create(notes[0], ("title", "1", At0900)), Create(notes[1], ("title", "2", At0900)));
        await PushAsync(Create(tag, ("name", "t", At0900)) with { Table = "tags" });
        await PushAsync(Create(notes[2], ("title", "3", At0900)), Create(notes[3], ("title", "4", At0900)));

        var first = await PullAsync(null);
        var second = await PullAsync(first.Cursor);
        var third = await PullAsync(second.Cursor);

        Assert.True(first.HasMore);
        Assert.Equal(SyncDatabaseFixture.PageSize, Count(first));
        Assert.False(second.HasMore);
        Assert.Equal(2, Count(second));
        Assert.Equal(0, Count(third));
        Assert.Equal(second.Cursor, third.Cursor);
        Assert.Equal(
            notes.Append(tag).Order(),
            new[] { first, second }.SelectMany(page => page.Changes.Values.SelectMany(rows => rows)).Select(row => row.Id).Order());
    }

    [Fact]
    public async Task Pull_returns_live_rows_whole_with_their_clocks()
    {
        var note = Guid.NewGuid();
        await PushAsync(Create(note, ("title", "Call bank", At0900)));
        await PushAsync(Edit(note, ("due", "2026-12-18", At0905)));

        var row = await PulledNoteAsync(note);

        Assert.Equal(["body", "due", "title"], row.Fields.Keys.Order());
        Assert.Equal(JsonValueKind.Null, row.Fields["body"].ValueKind);
        Assert.Equal(new Dictionary<string, string> { ["title"] = At0900, ["due"] = At0905 }, row.Clocks);
    }

    [Fact]
    public async Task Pull_stops_before_a_change_that_is_not_committed_yet()
    {
        var committedBefore = Guid.NewGuid();
        await PushAsync(Create(committedBefore, ("title", "before", At0900)));
        var start = await PullAsync(null);

        await using var open = fixture.ScopeFor(_space);
        var openContext = open.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        await using var transaction = await openContext.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        openContext.Notes.Add(new TestNote(new TestNoteId(Guid.NewGuid())) { Title = "uncommitted" });
        await openContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        var committedAfter = Guid.NewGuid();
        await PushAsync(Create(committedAfter, ("title", "after", At0900)));

        var whileOpen = await PullAsync(start.Cursor);
        Assert.Equal(0, Count(whileOpen));
        Assert.Equal(start.Cursor, whileOpen.Cursor);

        await transaction.CommitAsync(TestContext.Current.CancellationToken);
        var afterCommit = await PullAsync(start.Cursor);
        Assert.Equal(2, Count(afterCommit));
    }

    [Fact]
    public async Task A_stamp_far_ahead_of_the_server_is_clamped()
    {
        var note = Guid.NewGuid();

        await PushAsync(Create(note, ("title", "From the future", At1100)));

        var row = await PulledNoteAsync(note);
        Assert.Equal($"{fixture.Clock.Now.ToUnixTimeMilliseconds():D15}:00000:phone", row.Clocks["title"]);
    }

    [Fact]
    public async Task Invalid_mutations_are_rejected_with_a_reason_and_the_rest_apply()
    {
        var valid = Guid.NewGuid();

        var result = await PushAsync(
            Create(Guid.NewGuid(), ("title", "x", At0900)) with { Table = "unknown" },
            Create(Guid.NewGuid(), ("colour", "red", At0900)),
            Create(Guid.NewGuid(), ("title", "x", "yesterday")),
            Create(Guid.NewGuid(), ("due", "not a date", At0900)),
            Create(valid, ("title", "ok", At0900)));

        Assert.Equal(
            [SyncMutationResult.Rejected, SyncMutationResult.Rejected, SyncMutationResult.Rejected, SyncMutationResult.Rejected, SyncMutationResult.Accepted],
            result.Results.Select(r => r.Status));
        Assert.All(result.Results.Take(4), r => Assert.False(string.IsNullOrWhiteSpace(r.Reason)));
        Assert.Equal(valid, Assert.Single((await PullAllAsync()).Changes["notes"]).Id);
    }

    [Fact]
    public async Task A_row_of_another_space_can_be_neither_read_nor_changed()
    {
        var note = Guid.NewGuid();
        var otherSpace = new SpaceId(Guid.NewGuid());
        await PushAsync(otherSpace, [Create(note, ("title", "theirs", At0900))]);

        var result = await PushAsync(Edit(note, ("title", "mine", At0905)));

        Assert.Equal(SyncMutationResult.Rejected, Assert.Single(result.Results).Status);
        Assert.Empty((await PullAllAsync()).Changes);
        var theirs = Assert.Single((await PullAllAsync(otherSpace)).Changes["notes"]);
        Assert.Equal("theirs", theirs.Fields["title"].GetString());
    }

    [Fact]
    public async Task A_concurrent_change_to_the_same_row_fails_the_save()
    {
        var note = Guid.NewGuid();
        await PushAsync(Create(note, ("title", "A", At0900)));

        await using var stale = fixture.ScopeFor(_space);
        var staleContext = stale.ServiceProvider.GetRequiredService<SyncTestDbContext>();
        var staleNote = await staleContext.Notes.SingleAsync(n => n.Id == new TestNoteId(note), TestContext.Current.CancellationToken);
        await PushAsync(Edit(note, ("title", "B", At0905)));

        staleNote.Title = "C";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => staleContext.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_rejected_create_leaves_nothing_behind_and_the_rest_of_the_batch_applies()
    {
        var me = new UserProfileId(Guid.NewGuid());
        var rejected = Guid.NewGuid();
        var accepted = Guid.NewGuid();

        var result = await PushAsAsync(me, Card(rejected, new UserProfileId(Guid.NewGuid()), "theirs"), Card(accepted, me, "mine"));

        Assert.Equal([SyncMutationResult.Rejected, SyncMutationResult.Accepted], result.Results.Select(r => r.Status));
        Assert.Equal("Only the owner can change a card.", result.Results[0].Reason);
        await using var scope = fixture.ScopeFor(_space);
        var ids = await scope.ServiceProvider.GetRequiredService<SyncTestDbContext>().Cards
            .Select(card => card.Id).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(new TestCardId(accepted), Assert.Single(ids));
    }

    [Fact]
    public async Task A_rejected_edit_changes_nothing()
    {
        var owner = new UserProfileId(Guid.NewGuid());
        var card = Guid.NewGuid();
        await PushAsAsync(owner, Card(card, owner, "mine", shared: true));

        var edit = await PushAsAsync(new UserProfileId(Guid.NewGuid()), CardEdit(card, "title", "changed", At0905));
        var delete = await PushAsAsync(new UserProfileId(Guid.NewGuid()), Delete(card, At0905) with { Table = "cards" });

        Assert.Equal(SyncMutationResult.Rejected, Assert.Single(edit.Results).Status);
        Assert.Equal(SyncMutationResult.Rejected, Assert.Single(delete.Results).Status);
        Assert.Equal("mine", Assert.Single((await PullAllAsync(_space, owner)).Changes["cards"]).Fields["title"].GetString());
    }

    [Fact]
    public async Task Rules_judge_only_the_fields_that_really_change()
    {
        var owner = new UserProfileId(Guid.NewGuid());
        var other = new UserProfileId(Guid.NewGuid());
        var card = Guid.NewGuid();
        await PushAsAsync(owner, Card(card, owner, "mine", shared: true));

        var result = await PushAsAsync(
            other,
            CardEdit(card, "title", "older", At0900),
            CardEdit(card, "title", "mine", At0905),
            CardEdit(card, "title", "newer", At0910));

        Assert.Equal(
            [SyncMutationResult.Accepted, SyncMutationResult.Accepted, SyncMutationResult.Rejected],
            result.Results.Select(r => r.Status));
        Assert.Equal(At0901, Assert.Single((await PullAllAsync(_space, other)).Changes["cards"]).Clocks["title"]);
    }

    [Fact]
    public async Task Changes_made_by_the_rules_are_saved_with_the_push_and_not_repeated_by_a_replay()
    {
        var me = new UserProfileId(Guid.NewGuid());
        var create = Card(Guid.NewGuid(), me, "mine");

        await PushAsAsync(me, create);
        await PushAsAsync(me, create);

        Assert.Equal("mine", Assert.Single((await PullAllAsync(_space, me)).Changes["tags"]).Fields["name"].GetString());
    }

    [Fact]
    public async Task A_row_the_caller_cannot_see_is_a_removal_until_it_becomes_visible()
    {
        var owner = new UserProfileId(Guid.NewGuid());
        var other = new UserProfileId(Guid.NewGuid());
        var card = Guid.NewGuid();
        await PushAsAsync(owner, Card(card, owner, "mine"));

        var hidden = await PullAllAsync(_space, other);
        await PushAsAsync(owner, CardEdit(card, "shared", true, At0905));
        var shared = await PullAsync(_space, hidden.Cursor, other);
        await PushAsAsync(owner, CardEdit(card, "shared", false, At0910));
        var hiddenAgain = await PullAsync(_space, shared.Cursor, other);

        Assert.DoesNotContain("cards", hidden.Changes.Keys);
        Assert.Equal(card, Assert.Single(hidden.Removals["cards"]));
        Assert.Equal(card, Assert.Single(shared.Changes["cards"]).Id);
        Assert.Empty(shared.Removals);
        Assert.DoesNotContain("cards", hiddenAgain.Changes.Keys);
        Assert.Equal(card, Assert.Single(hiddenAgain.Removals["cards"]));
        Assert.Empty((await PullAllAsync(_space, owner)).Removals);
    }

    [Fact]
    public async Task A_read_only_field_is_pulled_without_a_clock_and_cannot_be_pushed()
    {
        var owner = new UserProfileId(Guid.NewGuid());
        var card = Guid.NewGuid();
        await PushAsAsync(owner, Card(card, owner, "mine"));

        var push = await PushAsAsync(owner, CardEdit(card, "titleLength", 99, At0910));

        var row = Assert.Single((await PullAllAsync(_space, owner)).Changes["cards"]);
        Assert.Equal("Field 'titleLength' is read-only.", Assert.Single(push.Results).Reason);
        Assert.Equal(4, row.Fields["titleLength"].GetInt32());
        Assert.DoesNotContain("titleLength", row.Clocks.Keys);
    }

    [Fact]
    public async Task A_project_pull_pages_through_its_visible_live_rows_only()
    {
        var owner = new UserProfileId(Guid.NewGuid());
        var other = new UserProfileId(Guid.NewGuid());
        var project = Guid.NewGuid();
        var shared = Enumerable.Range(0, SyncDatabaseFixture.PageSize + 2).Select(_ => Guid.NewGuid()).ToList();
        var hidden = Guid.NewGuid();
        var elsewhere = Guid.NewGuid();
        await PushAsAsync(owner, [.. shared.Select(id => Card(id, owner, "shared", true)), Card(hidden, owner, "hidden"), Card(elsewhere, owner, "elsewhere", true)]);
        await PushAsAsync(owner, [.. shared.Append(hidden).Select(id => CardEdit(id, "project", project, At0905))]);
        await PushAsAsync(owner, new SyncMutation(Guid.NewGuid(), "cards", shared[^1], null, At0910));

        var first = await PullAsync(_space, null, other, project);
        var second = await PullAsync(_space, first.Cursor, other, project);
        var unknown = await PullAsync(_space, null, other, Guid.NewGuid());

        Assert.True(first.HasMore);
        Assert.False(second.HasMore);
        Assert.Equal(["cards"], first.Changes.Keys);
        Assert.Equal(
            shared[..^1].Order(),
            first.Changes["cards"].Concat(second.Changes["cards"]).Select(row => row.Id).Order());
        Assert.All([first, second, unknown], page => Assert.True(page.Removals.Count == 0 && page.Tombstones.Count == 0));
        Assert.Empty(unknown.Changes);
    }

    private static SyncMutation Card(Guid id, UserProfileId owner, string title, bool shared = false) => new(
        Guid.NewGuid(),
        "cards",
        id,
        new Dictionary<string, SyncFieldChange>
        {
            ["title"] = new(JsonSerializer.SerializeToElement(title), At0901),
            ["owner"] = new(JsonSerializer.SerializeToElement(new { value = owner.Value }), At0901),
            ["shared"] = new(JsonSerializer.SerializeToElement(shared), At0901),
        },
        null);

    private static SyncMutation CardEdit(Guid id, string field, object value, string stamp) => new(
        Guid.NewGuid(),
        "cards",
        id,
        new Dictionary<string, SyncFieldChange> { [field] = new(JsonSerializer.SerializeToElement(value), stamp) },
        null);

    private static int Count(SyncPage page) =>
        page.Changes.Values.Sum(rows => rows.Count) + page.Tombstones.Values.Sum(ids => ids.Count) + page.Removals.Values.Sum(ids => ids.Count);

    private static SyncMutation Create(Guid id, params (string Field, string? Value, string Stamp)[] fields) => Edit(id, fields);

    private static SyncMutation Edit(Guid id, params (string Field, string? Value, string Stamp)[] fields) => new(
        Guid.NewGuid(),
        "notes",
        id,
        fields.ToDictionary(f => f.Field, f => new SyncFieldChange(JsonSerializer.SerializeToElement(f.Value), f.Stamp)),
        null);

    private static SyncMutation Delete(Guid id, string stamp) => new(Guid.NewGuid(), "notes", id, null, stamp);

    private Task<PushResult> PushAsync(params SyncMutation[] mutations) => PushAsync(_space, mutations);

    private Task<PushResult> PushAsAsync(UserProfileId member, params SyncMutation[] mutations) => PushAsync(_space, mutations, member);

    private async Task<PushResult> PushAsync(SpaceId spaceId, SyncMutation[] mutations, UserProfileId? member = null)
    {
        await using var scope = fixture.ScopeFor(spaceId, member);
        var handler = ActivatorUtilities.CreateInstance<PushChangesHandler>(scope.ServiceProvider);

        var result = await handler.Handle(new PushChangesCommand(mutations), TestContext.Current.CancellationToken);
        await scope.ServiceProvider.GetRequiredService<SyncTestDbContext>().SaveChangesAsync(TestContext.Current.CancellationToken);

        return result;
    }

    private Task<SyncPage> PullAsync(string? cursor) => PullAsync(_space, cursor);

    private async Task<SyncPage> PullAsync(SpaceId spaceId, string? cursor, UserProfileId? member = null, Guid? projectId = null)
    {
        await using var scope = fixture.ScopeFor(spaceId, member);
        var handler = ActivatorUtilities.CreateInstance<PullChangesHandler>(scope.ServiceProvider);

        var result = await handler.Handle(new PullChangesQuery(cursor, projectId), TestContext.Current.CancellationToken);

        return result.Value;
    }

    private Task<SyncPage> PullAllAsync() => PullAllAsync(_space);

    private async Task<SyncPage> PullAllAsync(SpaceId spaceId, UserProfileId? member = null)
    {
        var changes = new Dictionary<string, List<SyncRow>>();
        var tombstones = new Dictionary<string, List<Guid>>();
        var removals = new Dictionary<string, List<Guid>>();
        SyncPage page;
        string? cursor = null;
        do
        {
            page = await PullAsync(spaceId, cursor, member);
            foreach (var (table, rows) in page.Changes)
            {
                changes.TryAdd(table, []);
                changes[table].AddRange(rows);
            }

            foreach (var (table, ids) in page.Tombstones)
            {
                tombstones.TryAdd(table, []);
                tombstones[table].AddRange(ids);
            }

            foreach (var (table, ids) in page.Removals)
            {
                removals.TryAdd(table, []);
                removals[table].AddRange(ids);
            }

            cursor = page.Cursor;
        }
        while (page.HasMore);

        return new SyncPage(
            changes.ToDictionary(c => c.Key, c => (IReadOnlyList<SyncRow>)c.Value),
            tombstones.ToDictionary(t => t.Key, t => (IReadOnlyList<Guid>)t.Value),
            removals.ToDictionary(r => r.Key, r => (IReadOnlyList<Guid>)r.Value),
            page.Cursor,
            false);
    }

    private async Task<SyncRow> PulledNoteAsync(Guid id) =>
        Assert.Single((await PullAllAsync()).Changes["notes"], row => row.Id == id);

    private async Task<ulong> ChangeSeqOfAsync(Guid id)
    {
        await using var scope = fixture.ScopeFor(_space);
        var context = scope.ServiceProvider.GetRequiredService<SyncTestDbContext>();

        return await context.Notes
            .Where(n => n.Id == new TestNoteId(id))
            .Select(n => EF.Property<ulong>(n, SpaceScopedDbContext.ChangeSeq))
            .SingleAsync(TestContext.Current.CancellationToken);
    }
}
