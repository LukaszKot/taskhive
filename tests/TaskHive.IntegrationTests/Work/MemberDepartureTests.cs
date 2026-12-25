using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using TaskHive.Messaging;

namespace TaskHive.IntegrationTests.Work;

public class MemberDepartureTests(ApiFixture fixture) : ProjectTestsBase(fixture), IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Leaving_keeps_the_projects_and_hands_those_without_a_manager_to_the_space_owner()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var ownerId = Assert.Single(await SpacesOfAsync(owner)).MemberId;
        var (leaver, leaverId) = await MemberOfAsync(spaceId, "Member");
        var privateProject = await CreateProjectAsync(leaver, spaceId, "Private");
        var shared = await CreateProjectAsync(leaver, spaceId, "Limited");
        await AddMemberAsync(leaver, spaceId, shared, ownerId, "Guest");
        var ownersProject = await CreateProjectAsync(owner, spaceId);
        var membership = await AddMemberAsync(owner, spaceId, ownersProject, leaverId);
        var preference = Guid.CreateVersion7();
        await AcceptedAsync(leaver, spaceId, Preference(preference, ownersProject, leaverId, true));
        var start = await PullAsync(owner, spaceId);

        (await leaver.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token)).EnsureSuccessStatusCode();
        var logs = await DispatchAsync("MemberLeftSpace", spaceId);

        Assert.Empty(logs);
        var changed = await PullAsync(owner, spaceId, start.Cursor);
        Assert.Contains(membership, changed.Deleted("projectMembers"));
        Assert.Contains(preference, changed.Deleted("projectPreferences"));
        Assert.Contains(privateProject, changed.Rows("projects").Select(p => p.Id));

        var page = await PullAsync(owner, spaceId);
        Assert.Equal(new[] { privateProject, shared, ownersProject }.Order(), page.Rows("projects").Select(p => p.Id).Order());
        Assert.Equal("Private", page.Rows("projects").Single(p => p.Id == privateProject).Text("access"));
        Assert.Equal(3, page.Rows("projectMembers").Count);
        Assert.All(page.Rows("projectMembers"), member =>
        {
            Assert.Equal(ownerId, member.Fields["userProfileId"].GetGuid());
            Assert.Equal("Manager", member.Text("role"));
        });
    }

    [Fact]
    public async Task A_removed_member_is_replaced_only_where_they_were_the_last_manager_and_a_duplicate_changes_nothing()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (removed, removedId) = await MemberOfAsync(spaceId, "Member");
        var (colleague, colleagueId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(removed, spaceId, "Limited");
        await AddMemberAsync(removed, spaceId, project, colleagueId, "Manager");

        (await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{removedId}", Token)).EnsureSuccessStatusCode();
        await DispatchAsync("MemberRemovedFromSpace", spaceId);
        var handled = await PullAsync(colleague, spaceId);
        var redelivered = await DispatchAsync("MemberRemovedFromSpace", spaceId);
        var repeated = await DispatchAsync("MemberRemovedFromSpace", spaceId, Guid.NewGuid().ToString());

        Assert.EndsWith("MemberDepartureHandler has already handled it.", Assert.Single(redelivered));
        Assert.Equal(
            $"Ignored the departure of member {removedId}: they have no projects or active tasks in space {spaceId}.",
            Assert.Single(repeated));
        Assert.Equal(colleagueId, Assert.Single(handled.Rows("projectMembers")).Fields["userProfileId"].GetGuid());
        Assert.Equal(project, Assert.Single((await PullAsync(owner, spaceId)).Removed("projects")));
        Assert.Equal(handled.Cursor, (await PullAsync(colleague, spaceId, handled.Cursor)).Cursor);
    }

    [Fact]
    public async Task Active_tasks_pass_to_the_space_owner_where_they_can_work_and_otherwise_to_a_manager()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var ownerId = Assert.Single(await SpacesOfAsync(owner)).MemberId;
        var (leaver, leaverId) = await MemberOfAsync(spaceId, "Member");
        var (colleague, colleagueId) = await MemberOfAsync(spaceId, "Member");
        var shared = await CreateProjectAsync(owner, spaceId, "Limited");
        await AddMemberAsync(owner, spaceId, shared, leaverId);
        var foreign = await CreateProjectAsync(colleague, spaceId, "Limited");
        await AddMemberAsync(colleague, spaceId, foreign, leaverId);
        var own = await CreateProjectAsync(leaver, spaceId, "Private");
        var inShared = await CreateTaskAsync(leaver, spaceId, shared);
        var closed = await CreateTaskAsync(leaver, spaceId, shared);
        await AcceptedAsync(leaver, spaceId, Edit("tasks", closed, new { status = "Completed" }));
        var inForeign = await CreateTaskAsync(leaver, spaceId, foreign);
        var inOwn = await CreateTaskAsync(leaver, spaceId, own);
        var single = await CreateTaskAsync(leaver, spaceId);
        var closedSingle = await CreateTaskAsync(leaver, spaceId);
        await AcceptedAsync(leaver, spaceId, Edit("tasks", closedSingle, new { status = "Abandoned" }));
        var start = await PullAsync(owner, spaceId);

        (await leaver.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token)).EnsureSuccessStatusCode();
        var logs = await DispatchAsync("MemberLeftSpace", spaceId);

        Assert.Empty(logs);
        var changed = await PullAsync(owner, spaceId, start.Cursor);
        Assert.Equal(new[] { inShared, inOwn, single }.Order(), changed.Rows("tasks").Select(t => t.Id).Order());
        Assert.All(changed.Rows("tasks"), task => Assert.Equal(ownerId, task.Assignee));
        var page = await PullAsync(owner, spaceId);
        Assert.Equal(leaverId, page.Task(closed).Assignee);
        Assert.Contains(closedSingle, page.Removed("tasks"));
        Assert.Equal(colleagueId, (await PullAsync(colleague, spaceId)).Task(inForeign).Assignee);
    }

    [Fact]
    public async Task A_departed_person_with_only_single_tasks_passes_them_on()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (leaver, _) = await MemberOfAsync(spaceId, "Member");
        var single = await CreateTaskAsync(leaver, spaceId);

        (await leaver.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token)).EnsureSuccessStatusCode();
        await DispatchAsync("MemberLeftSpace", spaceId);

        Assert.Equal(single, Assert.Single((await PullAsync(owner, spaceId)).Rows("tasks")).Id);
    }

    [Fact]
    public async Task A_rejected_or_final_departure_publishes_nothing()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, _) = await MemberOfAsync(spaceId, "Member");
        var (_, otherId) = await MemberOfAsync(spaceId, "Member");
        await member.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{otherId}", Token);
        var (alone, aloneSpace) = await OnboardedUserAsync();
        await alone.DeleteAsync($"/api/v1/spaces/{aloneSpace}/members/me", Token);

        Assert.Null(await OutboxMessageAsync("MemberRemovedFromSpace", spaceId));
        Assert.Null(await OutboxMessageAsync("MemberLeftSpace", aloneSpace));
    }

    [Fact]
    public async Task A_departure_from_a_space_deleted_since_is_ignored()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (leaver, leaverId) = await MemberOfAsync(spaceId, "Member");
        await CreateProjectAsync(leaver, spaceId);
        (await leaver.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token)).EnsureSuccessStatusCode();
        (await owner.DeleteAsync($"/api/v1/spaces/{spaceId}", Token)).EnsureSuccessStatusCode();

        var logs = await DispatchAsync("MemberLeftSpace", spaceId);

        Assert.Equal(0, await RowsOfSpaceAsync(spaceId));
        Assert.Equal($"Ignored the departure of member {leaverId}: space {spaceId} no longer exists.", Assert.Single(logs));
    }

    [Fact]
    public async Task A_departure_of_someone_who_has_rejoined_since_is_ignored()
    {
        var (_, spaceId) = await OnboardedUserAsync();
        var (leaver, leaverId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(leaver, spaceId, "Private");
        (await leaver.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token)).EnsureSuccessStatusCode();
        await RejoinAsync(spaceId, leaverId);

        var logs = await DispatchAsync("MemberLeftSpace", spaceId);

        Assert.Equal(project, Assert.Single((await PullAsync(leaver, spaceId)).Rows("projects")).Id);
        Assert.Equal($"Ignored the departure of member {leaverId}: they are a member of space {spaceId} again.", Assert.Single(logs));
    }

    private async Task RejoinAsync(Guid spaceId, Guid memberId)
    {
        await using var connection = new SqlConnection(Fixture.DatabaseConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new SqlCommand(
            "INSERT INTO spaces.Memberships (SpaceId, UserProfileId, Role, JoinedAt) VALUES (@spaceId, @memberId, 'Member', SYSDATETIMEOFFSET());",
            connection);
        command.Parameters.AddWithValue("@spaceId", spaceId);
        command.Parameters.AddWithValue("@memberId", memberId);
        await command.ExecuteNonQueryAsync(Token);
    }

    private async Task<IReadOnlyCollection<string>> DispatchAsync(string type, Guid spaceId, string? messageId = null)
    {
        var message = await OutboxMessageAsync(type, spaceId);
        Assert.NotNull(message);
        using var logs = new LogCollector();
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:TaskHive", Fixture.DatabaseConnectionString)
            .ConfigureLogging(logging => logging.AddProvider(logs)));

        var result = await factory.Services.GetRequiredService<IntegrationEventDispatcher>().DispatchAsync(
            type,
            messageId ?? message.Value.Id.ToString(),
            BinaryData.FromString(message.Value.Payload),
            Token);

        Assert.Equal(DispatchResult.Handled, result);

        return logs.Messages;
    }

    private async Task<(Guid Id, string Payload)?> OutboxMessageAsync(string type, Guid spaceId)
    {
        await using var connection = new SqlConnection(Fixture.DatabaseConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new SqlCommand(
            "SELECT Id, Payload FROM spaces.OutboxMessages WHERE Type = @type AND JSON_VALUE(Payload, '$.SpaceId') = @spaceId;",
            connection);
        command.Parameters.AddWithValue("@type", type);
        command.Parameters.AddWithValue("@spaceId", spaceId.ToString());
        await using var reader = await command.ExecuteReaderAsync(Token);

        return await reader.ReadAsync(Token) ? (reader.GetGuid(0), reader.GetString(1)) : null;
    }
}
