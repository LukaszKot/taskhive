using System.Net;

using Microsoft.Data.SqlClient;

namespace TaskHive.IntegrationTests.Work;

public class TaskSyncTests(ApiFixture fixture) : ProjectTestsBase(fixture), IClassFixture<ApiFixture>
{
    private const string NotFound = "The task was not found.";

    [Fact]
    public async Task A_task_belongs_to_its_creator_and_every_field_comes_back()
    {
        var (owner, spaceId, me) = await OwnerAsync();
        var project = await CreateProjectAsync(owner, spaceId);
        var id = Guid.CreateVersion7();

        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { name = " Water ", projectId = project, due = "2026-12-28T14:30", starred = true }));

        var task = (await PullAsync(owner, spaceId)).Task(id);
        Assert.Equal("Water", task.Text("name"));
        Assert.Equal(project, task.Fields["projectId"].GetGuid());
        Assert.Equal(me, task.Assignee);
        Assert.Equal("2026-12-28T14:30", task.Text("due"));
        Assert.True(task.Fields["starred"].GetBoolean());
        Assert.Equal("Active", task.Text("status"));
        Assert.Equal(me, task.Fields["createdBy"].GetGuid());
        Assert.InRange(task.Fields["createdAt"].GetDateTimeOffset(), DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddMinutes(2));
        Assert.Null(task.Text("closedAt"));
        Assert.DoesNotContain("createdBy", task.Clocks.Keys);
        Assert.Contains("assigneeId", task.Clocks.Keys);
    }

    [Fact]
    public async Task A_due_date_loses_its_time_and_is_cleared()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var id = await CreateTaskAsync(owner, spaceId);

        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { due = "2026-12-28T14:30" }));
        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { due = "2026-12-29" }));
        var dated = (await PullAsync(owner, spaceId)).Task(id);
        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { due = (string?)null }));

        Assert.Equal("2026-12-29", dated.Text("due"));
        Assert.Null((await PullAsync(owner, spaceId)).Task(id).Text("due"));
    }

    [Fact]
    public async Task A_project_its_task_and_a_reassignment_arrive_in_one_push()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var (_, colleagueId) = await MemberOfAsync(spaceId, "Member");
        var project = Guid.CreateVersion7();
        var id = Guid.CreateVersion7();

        await AcceptedAsync(
            owner,
            spaceId,
            Edit("projects", project, new { name = "Garden" }),
            Membership(Guid.CreateVersion7(), project, colleagueId),
            Edit("tasks", id, new { name = "Water", projectId = project }),
            Edit("tasks", id, new { assigneeId = colleagueId }));

        Assert.Equal(colleagueId, (await PullAsync(owner, spaceId)).Task(id).Assignee);
    }

    [Fact]
    public async Task Invalid_values_and_read_only_fields_are_rejected_with_a_reason()
    {
        var (owner, spaceId, me) = await OwnerAsync();
        var id = await CreateTaskAsync(owner, spaceId);

        Assert.Equal("A task needs a name.", await RejectedAsync(owner, spaceId, Edit("tasks", Guid.CreateVersion7(), new { starred = true })));
        Assert.Equal("A task name must be 1 to 255 characters.", await RejectedAsync(owner, spaceId, Edit("tasks", id, new { name = " " })));
        Assert.Equal("'Done' is not a task status. Use Active, Completed or Abandoned.", await RejectedAsync(owner, spaceId, Edit("tasks", id, new { status = "Done" })));
        Assert.Equal("Field 'createdBy' is read-only.", await RejectedAsync(owner, spaceId, Edit("tasks", id, new { createdBy = me })));
        Assert.Equal("Field 'closedAt' is read-only.", await RejectedAsync(owner, spaceId, Edit("tasks", id, new { closedAt = "2020-01-01T00:00:00Z" })));
    }

    [Fact]
    public async Task Closing_and_restoring_a_task()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var id = await CreateTaskAsync(owner, spaceId);

        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { status = "Completed" }));
        var completed = (await PullAsync(owner, spaceId)).Task(id);
        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { status = "Active" }));
        var restored = (await PullAsync(owner, spaceId)).Task(id);
        await AcceptedAsync(owner, spaceId, Edit("tasks", id, new { status = "Abandoned" }));
        var abandoned = (await PullAsync(owner, spaceId)).Task(id);

        Assert.Equal(
            long.Parse(completed.Clocks["status"].Split(':')[0]),
            completed.Fields["closedAt"].GetDateTimeOffset().ToUnixTimeMilliseconds());
        Assert.Null(restored.Text("closedAt"));
        Assert.NotNull(abandoned.Text("closedAt"));
    }

    [Fact]
    public async Task Members_work_on_every_task_while_guests_and_outsiders_only_look()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var (guest, guestId) = await MemberOfAsync(spaceId, "Member");
        var (outsider, outsiderId) = await MemberOfAsync(spaceId, "Admin");
        var project = await CreateProjectAsync(owner, spaceId);
        await AddMemberAsync(owner, spaceId, project, memberId);
        await AddMemberAsync(owner, spaceId, project, guestId, "Guest");
        var id = await CreateTaskAsync(owner, spaceId, project);

        await AcceptedAsync(member, spaceId, Edit("tasks", id, new { name = "Prune", assigneeId = memberId, starred = true }));
        foreach (var onlooker in new[] { guest, outsider })
        {
            const string reason = "Only a project manager or member can do this.";
            Assert.Equal(reason, await RejectedAsync(onlooker, spaceId, Edit("tasks", id, new { name = "Mine" })));
            Assert.Equal(reason, await RejectedAsync(onlooker, spaceId, Delete("tasks", id)));
            Assert.Equal(reason, await RejectedAsync(onlooker, spaceId, Edit("tasks", Guid.CreateVersion7(), new { name = "New", projectId = project })));
            Assert.Equal("Prune", (await PullAsync(onlooker, spaceId)).Task(id).Text("name"));
        }

        foreach (var person in new[] { guestId, outsiderId })
        {
            Assert.Equal(
                "A task's assignee must be a manager or member of its project.",
                await RejectedAsync(owner, spaceId, Edit("tasks", id, new { assigneeId = person })));
        }
    }

    [Fact]
    public async Task Single_tasks_are_seen_and_changed_only_by_their_owner()
    {
        var (owner, spaceId, ownerId) = await OwnerAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var id = await CreateTaskAsync(member, spaceId);

        Assert.Equal(id, Assert.Single((await PullAsync(owner, spaceId)).Removed("tasks")));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("tasks", id, new { name = "Water" })));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Delete("tasks", id)));
        Assert.Equal("A single task stays with its owner.", await RejectedAsync(member, spaceId, Edit("tasks", id, new { assigneeId = ownerId })));
        await AcceptedAsync(member, spaceId, Edit("tasks", id, new { name = "Prune" }));
        Assert.Equal(memberId, (await PullAsync(member, spaceId)).Task(id).Assignee);
        await AcceptedAsync(member, spaceId, Delete("tasks", id));
        Assert.Equal(id, Assert.Single((await PullAsync(member, spaceId)).Deleted("tasks")));
    }

    [Fact]
    public async Task A_task_given_to_a_colleague_is_seen_only_by_them()
    {
        var (owner, spaceId, ownerId) = await OwnerAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");

        var id = await CreateTaskAsync(owner, spaceId, assigneeId: memberId);

        var task = (await PullAsync(member, spaceId)).Task(id);
        Assert.Equal((memberId, ownerId), (task.Assignee, task.Fields["createdBy"].GetGuid()));
        Assert.Equal(id, Assert.Single((await PullAsync(owner, spaceId)).Removed("tasks")));
        Assert.Equal(
            "Only a member of the space can be given a task.",
            await RejectedAsync(owner, spaceId, Edit("tasks", Guid.CreateVersion7(), new { name = "Water", assigneeId = Guid.NewGuid() })));
    }

    [Fact]
    public async Task A_hidden_project_and_its_tasks_are_not_found()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var (member, _) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(member, spaceId, "Limited");
        var id = await CreateTaskAsync(member, spaceId, project);

        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("tasks", id, new { name = "Water" })));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("tasks", id, new { name = "Other" })));
        Assert.Equal(
            "The project was not found.",
            await RejectedAsync(owner, spaceId, Edit("tasks", Guid.CreateVersion7(), new { name = "Water", projectId = project })));
        Assert.Empty((await PullAsync(owner, spaceId, projectId: project)).Changes);
    }

    [Fact]
    public async Task Managers_space_admins_in_the_project_and_the_author_at_first_delete_tasks()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var (admin, adminId) = await MemberOfAsync(spaceId, "Admin");
        var (author, authorId) = await MemberOfAsync(spaceId, "Member");
        var (colleague, colleagueId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        foreach (var person in new[] { adminId, authorId, colleagueId })
        {
            await AddMemberAsync(owner, spaceId, project, person);
        }

        var tasks = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            tasks.Add(await CreateTaskAsync(author, spaceId, project));
        }

        await ExecuteAsync("UPDATE work.Tasks SET CreatedAt = DATEADD(minute, -6, CreatedAt) WHERE Id = @id;", tasks[3]);

        const string reason = "Only a project manager, a space admin or the author within 5 minutes can delete a task.";
        Assert.Equal(reason, await RejectedAsync(colleague, spaceId, Delete("tasks", tasks[0])));
        Assert.Equal(reason, await RejectedAsync(author, spaceId, Delete("tasks", tasks[3])));
        await AcceptedAsync(author, spaceId, Delete("tasks", tasks[0]));
        await AcceptedAsync(admin, spaceId, Delete("tasks", tasks[1]));
        await AcceptedAsync(owner, spaceId, Delete("tasks", tasks[2]));
        Assert.Equal(tasks[..3].Order(), (await PullAsync(colleague, spaceId)).Deleted("tasks").Order());
    }

    [Fact]
    public async Task Tasks_of_an_ended_project_are_frozen_until_it_is_restored_and_go_with_it()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var project = await CreateProjectAsync(owner, spaceId);
        var id = await CreateTaskAsync(owner, spaceId, project);
        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { state = "Ended" }));

        const string reason = "The project has ended. Restore it first.";
        Assert.Equal(reason, await RejectedAsync(owner, spaceId, Edit("tasks", id, new { status = "Completed" })));
        Assert.Equal(reason, await RejectedAsync(owner, spaceId, Delete("tasks", id)));
        Assert.Equal(reason, await RejectedAsync(owner, spaceId, Edit("tasks", Guid.CreateVersion7(), new { name = "New", projectId = project })));

        await AcceptedAsync(
            owner,
            spaceId,
            Edit("projects", project, new { state = "Active" }),
            Edit("tasks", id, new { status = "Completed" }),
            Edit("projects", project, new { state = "Ended" }),
            Delete("projects", project));
        Assert.Equal(id, Assert.Single((await PullAsync(owner, spaceId)).Deleted("tasks")));
    }

    [Fact]
    public async Task A_task_never_moves_to_another_project()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var project = await CreateProjectAsync(owner, spaceId);
        var single = await CreateTaskAsync(owner, spaceId);
        var inProject = await CreateTaskAsync(owner, spaceId, project);

        const string reason = "A task's project can't change.";
        Assert.Equal(reason, await RejectedAsync(owner, spaceId, Edit("tasks", single, new { projectId = project })));
        Assert.Equal(reason, await RejectedAsync(owner, spaceId, Edit("tasks", inProject, new { projectId = (Guid?)null })));
    }

    [Fact]
    public async Task Someone_added_later_pulls_the_older_tasks_of_the_project()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId, "Limited");
        var id = await CreateTaskAsync(owner, spaceId, project);
        await CreateTaskAsync(owner, spaceId);
        var before = await PullAsync(member, spaceId);

        await AddMemberAsync(owner, spaceId, project, memberId);

        var after = await PullAsync(member, spaceId, before.Cursor);
        var scoped = await PullAsync(member, spaceId, projectId: project);
        Assert.Equal(project, Assert.Single(after.Rows("projects")).Id);
        Assert.Empty(after.Rows("tasks"));
        Assert.Equal(["tasks"], scoped.Changes.Keys);
        Assert.Equal(id, Assert.Single(scoped.Rows("tasks")).Id);
        Assert.Empty(scoped.Removals);
    }

    [Theory]
    [InlineData("leaves")]
    [InlineData("is removed")]
    [InlineData("becomes a guest")]
    public async Task Active_tasks_of_someone_who_stops_working_in_a_project_pass_to_a_manager(string change)
    {
        var (owner, spaceId, ownerId) = await OwnerAsync();
        var (second, secondId) = await MemberOfAsync(spaceId, "Member");
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        await AddMemberAsync(owner, spaceId, project, secondId, "Manager");
        var membership = await AddMemberAsync(owner, spaceId, project, memberId);
        var active = await CreateTaskAsync(member, spaceId, project);
        var closed = await CreateTaskAsync(member, spaceId, project);
        await AcceptedAsync(member, spaceId, Edit("tasks", closed, new { status = "Completed" }));
        var single = await CreateTaskAsync(member, spaceId);

        await (change switch
        {
            "leaves" => AcceptedAsync(member, spaceId, Delete("projectMembers", membership)),
            "is removed" => AcceptedAsync(second, spaceId, Delete("projectMembers", membership)),
            _ => AcceptedAsync(second, spaceId, Edit("projectMembers", membership, new { role = "Guest" })),
        });

        var page = await PullAsync(owner, spaceId);
        Assert.Equal(change == "leaves" ? ownerId : secondId, page.Task(active).Assignee);
        Assert.Equal(memberId, page.Task(closed).Assignee);
        Assert.Equal(memberId, (await PullAsync(member, spaceId)).Task(single).Assignee);

        await AcceptedAsync(second, spaceId, Edit("tasks", closed, new { status = "Active" }));
        Assert.Equal(secondId, (await PullAsync(owner, spaceId)).Task(closed).Assignee);
    }

    [Fact]
    public async Task A_task_of_another_space_can_be_neither_read_nor_changed()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        var project = await CreateProjectAsync(owner, spaceId);
        var id = await CreateTaskAsync(owner, spaceId, project);
        var (stranger, strangerSpace, _) = await OwnerAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await SendPushAsync(stranger, spaceId, Edit("tasks", id, new { name = "Mine" }))).StatusCode);
        Assert.Equal("The ID is already in use.", await RejectedAsync(stranger, strangerSpace, Edit("tasks", id, new { name = "Mine" })));
        Assert.Equal(
            "The project was not found.",
            await RejectedAsync(stranger, strangerSpace, Edit("tasks", Guid.CreateVersion7(), new { name = "Mine", projectId = project })));

        Assert.Empty((await PullAsync(stranger, strangerSpace)).Changes);
        Assert.Empty((await PullAsync(stranger, strangerSpace, projectId: project)).Changes);
        Assert.Equal("Water", (await PullAsync(owner, spaceId)).Task(id).Text("name"));
    }

    [Fact]
    public async Task Deleting_the_space_erases_its_tasks()
    {
        var (owner, spaceId, _) = await OwnerAsync();
        await CreateTaskAsync(owner, spaceId, await CreateProjectAsync(owner, spaceId));
        await AcceptedAsync(owner, spaceId, Delete("tasks", await CreateTaskAsync(owner, spaceId)));

        (await owner.DeleteAsync($"/api/v1/spaces/{spaceId}", Token)).EnsureSuccessStatusCode();

        Assert.Equal(0, await RowsOfSpaceAsync(spaceId));
    }

    private async Task<(HttpClient Client, Guid SpaceId, Guid MemberId)> OwnerAsync()
    {
        var (client, spaceId) = await OnboardedUserAsync();

        return (client, spaceId, Assert.Single(await SpacesOfAsync(client)).MemberId);
    }

    private async Task ExecuteAsync(string sql, Guid id)
    {
        await using var connection = new SqlConnection(Fixture.DatabaseConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@id", id);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(Token));
    }
}
