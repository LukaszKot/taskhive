using System.Net;

namespace TaskHive.IntegrationTests.Work;

public class ProjectSyncTests(ApiFixture fixture) : ProjectTestsBase(fixture), IClassFixture<ApiFixture>
{
    private const string NotFound = "The project was not found.";

    [Fact]
    public async Task Creating_a_project_makes_the_creator_its_manager_once()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var me = Assert.Single(await SpacesOfAsync(owner)).MemberId;
        var project = Guid.CreateVersion7();
        var create = Edit("projects", project, new { name = " Garden ", purpose = "Grow food" });

        await AcceptedAsync(owner, spaceId, create);
        await AcceptedAsync(owner, spaceId, create);

        var page = await PullAsync(owner, spaceId);
        var row = Assert.Single(page.Rows("projects"));
        Assert.Equal(project, row.Id);
        Assert.Equal(
            ["Garden", "Grow food", "Blue", "Open", "Active"],
            new[] { "name", "purpose", "colour", "access", "state" }.Select(row.Text));
        var member = Assert.Single(page.Rows("projectMembers"));
        Assert.Equal(project, member.Fields["projectId"].GetGuid());
        Assert.Equal(me, member.Fields["userProfileId"].GetGuid());
        Assert.Equal("Manager", member.Text("role"));
        Assert.All(member.Clocks.Values, stamp => Assert.EndsWith(":server", stamp, StringComparison.Ordinal));
        Assert.Equal(["projectId", "role", "userProfileId"], member.Clocks.Keys.Order());
    }

    [Fact]
    public async Task Invalid_values_are_rejected_with_a_reason()
    {
        var (owner, spaceId) = await OnboardedUserAsync();

        Assert.Equal("A project needs a name.", await RejectedAsync(owner, spaceId, Edit("projects", Guid.NewGuid(), new { colour = "Red" })));
        Assert.Equal("Magenta is not a colour.", await RejectedAsync(owner, spaceId, Edit("projects", Guid.NewGuid(), new { name = "A", colour = "Magenta" })));
        Assert.Empty((await PullAsync(owner, spaceId)).Changes);
    }

    [Fact]
    public async Task A_member_edits_nothing_and_a_manager_edits_every_field()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Admin");
        var project = await CreateProjectAsync(owner, spaceId);
        await AddMemberAsync(owner, spaceId, project, memberId);

        await RejectedAsync(member, spaceId, Edit("projects", project, new { name = "Mine" }));
        await RejectedAsync(member, spaceId, Edit("projects", project, new { state = "Ended" }));
        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { name = "Allotment", purpose = "Food", colour = "Green", access = "Limited" }));

        var row = Assert.Single((await PullAsync(member, spaceId)).Rows("projects"));
        Assert.Equal(["Allotment", "Food", "Green", "Limited"], new[] { "name", "purpose", "colour", "access" }.Select(row.Text));
    }

    [Fact]
    public async Task Repeating_a_value_without_the_right_to_change_it_does_not_block_a_managers_edit()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (outsider, _) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var managersEdit = Edit("projects", project, new { name = "Allotment", access = "Limited", state = "Ended" });

        await AcceptedAsync(outsider, spaceId, Edit("projects", project, new { name = "Garden", access = "Open", state = "Active" }));
        await AcceptedAsync(owner, spaceId, managersEdit);

        var row = Assert.Single((await PullAsync(owner, spaceId)).Rows("projects"));
        Assert.Equal(["Allotment", "Limited", "Ended"], new[] { "name", "access", "state" }.Select(row.Text));
    }

    [Fact]
    public async Task Anyone_in_the_space_joins_leaves_and_rejoins_an_open_project_in_one_push()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        await AcceptedAsync(member, spaceId, Membership(first, project, memberId));

        await AcceptedAsync(member, spaceId, Delete("projectMembers", first), Membership(second, project, memberId));

        var page = await PullAsync(owner, spaceId);
        Assert.Contains(first, page.Deleted("projectMembers"));
        Assert.Equal("Member", page.Rows("projectMembers").Single(m => m.Id == second).Text("role"));
        Assert.Equal(
            "This person is already in the project.",
            await RejectedAsync(member, spaceId, Membership(Guid.CreateVersion7(), project, memberId)));
    }

    [Fact]
    public async Task A_project_and_its_people_can_be_created_in_one_push()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (guest, guestId) = await MemberOfAsync(spaceId, "Member");
        var project = Guid.CreateVersion7();

        await AcceptedAsync(
            owner,
            spaceId,
            Edit("projects", project, new { name = "Garden", access = "Limited" }),
            Membership(Guid.CreateVersion7(), project, guestId, "Guest"));

        Assert.Equal(2, (await PullAsync(guest, spaceId)).Rows("projectMembers").Count);
    }

    [Fact]
    public async Task Only_people_in_the_space_can_be_added()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var project = await CreateProjectAsync(owner, spaceId, "Limited");

        Assert.Equal(
            "Only members of the space can be added to a project.",
            await RejectedAsync(owner, spaceId, Membership(Guid.CreateVersion7(), project, Guid.NewGuid())));
    }

    [Theory]
    [InlineData("Limited")]
    [InlineData("Private")]
    public async Task A_hidden_project_is_invisible_to_the_space_owner_and_does_not_confirm_guesses(string access)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var ownerId = Assert.Single(await SpacesOfAsync(owner)).MemberId;
        var (creator, _) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(creator, spaceId, access);
        var membership = Assert.Single((await PullAsync(creator, spaceId)).Rows("projectMembers")).Id;

        var page = await PullAsync(owner, spaceId);
        Assert.Empty(page.Changes);
        Assert.Equal(project, Assert.Single(page.Removed("projects")));
        Assert.Equal(membership, Assert.Single(page.Removed("projectMembers")));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("projects", project, new { name = "Garden" })));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("projects", project, new { name = "Wrong" })));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Edit("projectMembers", membership, new { role = "Manager" })));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Delete("projects", project)));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Membership(Guid.CreateVersion7(), project, ownerId)));
        Assert.Equal(NotFound, await RejectedAsync(owner, spaceId, Preference(Guid.CreateVersion7(), project, ownerId, true)));
    }

    [Fact]
    public async Task Losing_access_returns_removals_and_regaining_it_returns_everything_again()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var favourite = Guid.CreateVersion7();
        await AcceptedAsync(member, spaceId, Preference(favourite, project, memberId, true));
        var start = await PullAsync(member, spaceId);

        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { access = "Limited" }));
        var lost = await PullAsync(member, spaceId, start.Cursor);
        await AddMemberAsync(owner, spaceId, project, memberId, "Guest");
        var regained = await PullAsync(member, spaceId, lost.Cursor);

        Assert.Empty(lost.Changes);
        Assert.Equal(project, Assert.Single(lost.Removed("projects")));
        Assert.Single(lost.Removed("projectMembers"));
        Assert.Equal(favourite, Assert.Single(lost.Removed("projectPreferences")));
        Assert.Equal(project, Assert.Single(regained.Rows("projects")).Id);
        Assert.Equal(2, regained.Rows("projectMembers").Count);
        Assert.Equal(favourite, Assert.Single(regained.Rows("projectPreferences")).Id);
        Assert.Empty(regained.Removals);
    }

    [Fact]
    public async Task A_removed_person_loses_a_limited_project()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId, "Limited");
        var membership = await AddMemberAsync(owner, spaceId, project, memberId);
        var start = await PullAsync(member, spaceId);

        await AcceptedAsync(owner, spaceId, Delete("projectMembers", membership));

        var page = await PullAsync(member, spaceId, start.Cursor);
        Assert.Equal(project, Assert.Single(page.Removed("projects")));
        Assert.Contains(membership, page.Deleted("projectMembers"));
        Assert.Empty(page.Changes);
    }

    [Fact]
    public async Task Preferences_are_private_and_a_favourite_is_followed_until_unfollowed()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var preference = Guid.CreateVersion7();

        await AcceptedAsync(member, spaceId, Preference(preference, project, memberId, true));
        var favourite = Assert.Single((await PullAsync(member, spaceId)).Rows("projectPreferences"));
        await AcceptedAsync(member, spaceId, Edit("projectPreferences", preference, new { following = false }));
        var unfollowed = Assert.Single((await PullAsync(member, spaceId)).Rows("projectPreferences"));

        Assert.True(favourite.Fields["following"].GetBoolean());
        Assert.Equal(favourite.Clocks["favourite"], favourite.Clocks["following"]);
        Assert.True(unfollowed.Fields["favourite"].GetBoolean());
        Assert.False(unfollowed.Fields["following"].GetBoolean());
        Assert.Empty((await PullAsync(owner, spaceId)).Rows("projectPreferences"));
        await RejectedAsync(owner, spaceId, Edit("projectPreferences", preference, new { favourite = false }));
        await RejectedAsync(owner, spaceId, Preference(Guid.CreateVersion7(), project, memberId, true));
        await RejectedAsync(member, spaceId, Preference(Guid.CreateVersion7(), project, memberId, false));
    }

    [Fact]
    public async Task A_project_ends_is_restored_and_is_deleted_only_once_ended()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");
        var me = (await SpacesOfAsync(owner)).Single(s => s.Id == spaceId).MemberId;
        var project = await CreateProjectAsync(owner, spaceId);
        await AcceptedAsync(owner, spaceId, Preference(Guid.CreateVersion7(), project, me, true));

        Assert.Equal("End the project before deleting it.", await RejectedAsync(owner, spaceId, Delete("projects", project)));
        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { state = "Ended" }));
        await RejectedAsync(owner, spaceId, Edit("projects", project, new { name = "Late" }));
        await RejectedAsync(member, spaceId, Membership(Guid.CreateVersion7(), project, memberId));
        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { state = "Active", name = "Restored" }));
        await AcceptedAsync(owner, spaceId, Edit("projects", project, new { state = "Ended" }), Delete("projects", project));

        var page = await PullAsync(member, spaceId);
        Assert.Empty(page.Changes);
        Assert.Empty(page.Removals);
        Assert.Equal(project, Assert.Single(page.Deleted("projects")));
        Assert.Single(page.Deleted("projectMembers"));
        Assert.Single(page.Deleted("projectPreferences"));
    }

    [Fact]
    public async Task A_member_row_never_moves_to_another_person_or_project()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (_, memberId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var other = await CreateProjectAsync(owner, spaceId);
        var membership = await AddMemberAsync(owner, spaceId, project, memberId);

        await RejectedAsync(owner, spaceId, Edit("projectMembers", membership, new { projectId = other }));
        await RejectedAsync(owner, spaceId, Edit("projectMembers", membership, new { userProfileId = Guid.NewGuid() }));
    }

    [Fact]
    public async Task A_project_always_keeps_a_manager_even_when_two_step_down_at_once()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (second, secondId) = await MemberOfAsync(spaceId, "Member");
        var project = await CreateProjectAsync(owner, spaceId);
        var ownerRow = Assert.Single((await PullAsync(owner, spaceId)).Rows("projectMembers")).Id;
        await RejectedAsync(owner, spaceId, Edit("projectMembers", ownerRow, new { role = "Member" }));
        var secondRow = await AddMemberAsync(owner, spaceId, project, secondId, "Manager");

        for (var round = 0; round < 10; round++)
        {
            var responses = await Task.WhenAll(
                SendPushAsync(owner, spaceId, Edit("projectMembers", ownerRow, new { role = "Member" })),
                SendPushAsync(second, spaceId, Edit("projectMembers", secondRow, new { role = "Member" })));
            Assert.All(responses, r => Assert.Contains(r.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));

            var managers = (await PullAsync(owner, spaceId)).Rows("projectMembers").Where(m => m.Text("role") == "Manager").ToList();
            var manager = Assert.Single(managers).Id;
            await AcceptedAsync(
                manager == ownerRow ? owner : second,
                spaceId,
                Edit("projectMembers", manager == ownerRow ? secondRow : ownerRow, new { role = "Manager" }));
        }
    }

    [Fact]
    public async Task A_project_of_another_space_can_be_neither_read_nor_changed()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var project = await CreateProjectAsync(owner, spaceId);
        var (stranger, strangerSpace) = await OnboardedUserAsync();
        var strangerId = Assert.Single(await SpacesOfAsync(stranger)).MemberId;

        Assert.Equal(HttpStatusCode.NotFound, (await SendPushAsync(stranger, spaceId, Edit("projects", project, new { name = "Mine" }))).StatusCode);
        await RejectedAsync(stranger, strangerSpace, Edit("projects", project, new { name = "Mine" }));
        Assert.Equal(NotFound, await RejectedAsync(stranger, strangerSpace, Membership(Guid.CreateVersion7(), project, strangerId)));

        var page = await PullAsync(stranger, strangerSpace);
        Assert.Empty(page.Changes);
        Assert.Empty(page.Removals);
        Assert.Equal("Garden", Assert.Single((await PullAsync(owner, spaceId)).Rows("projects")).Text("name"));
    }

    [Fact]
    public async Task Deleting_the_space_erases_its_projects()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var me = Assert.Single(await SpacesOfAsync(owner)).MemberId;
        var kept = await CreateProjectAsync(owner, spaceId);
        await AcceptedAsync(owner, spaceId, Preference(Guid.CreateVersion7(), kept, me, true));
        var deleted = await CreateProjectAsync(owner, spaceId);
        await AcceptedAsync(owner, spaceId, Edit("projects", deleted, new { state = "Ended" }), Delete("projects", deleted));
        Assert.True(await RowsOfSpaceAsync(spaceId) > 2);

        (await owner.DeleteAsync($"/api/v1/spaces/{spaceId}", Token)).EnsureSuccessStatusCode();

        Assert.Equal(0, await RowsOfSpaceAsync(spaceId));
    }
}
