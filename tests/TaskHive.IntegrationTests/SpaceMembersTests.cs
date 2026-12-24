using System.Net;
using System.Net.Http.Json;

namespace TaskHive.IntegrationTests;

public class SpaceMembersTests(ApiFixture fixture) : SpaceTestsBase(fixture), IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Every_member_sees_the_members_with_their_roles()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (_, adminId) = await MemberOfAsync(spaceId, "Admin");
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");

        var members = await MembersAsync(member, spaceId);

        Assert.Equal(["Owner", "Admin", "Member"], members.Select(m => m.Role));
        Assert.Equal([adminId, memberId], members.Skip(1).Select(m => m.Id));
        Assert.Equal([false, false, true], members.Select(m => m.IsYou));
        Assert.True((await MembersAsync(owner, spaceId))[0].IsYou);
    }

    [Fact]
    public async Task A_space_tells_each_member_their_own_ID()
    {
        var (_, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");

        Assert.Equal(memberId, (await SpacesOfAsync(member)).Single(s => s.Id == spaceId).MemberId);
        Assert.Equal(memberId, (await member.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.MemberId);
    }

    [Fact]
    public async Task A_created_space_tells_its_owner_their_own_ID()
    {
        var (owner, _) = await OnboardedUserAsync();

        var response = await owner.PostAsJsonAsync("/api/v1/spaces", new { name = "Work" }, Token);
        var space = await response.Content.ReadFromJsonAsync<Space>(Token);

        Assert.Equal((await MembersAsync(owner, space!.Id)).Single().Id, space.MemberId);
    }

    [Theory]
    [InlineData("Owner", HttpStatusCode.NoContent)]
    [InlineData("Admin", HttpStatusCode.NoContent)]
    [InlineData("Member", HttpStatusCode.Forbidden)]
    public async Task Promoting_a_member_to_admin(string actorRole, HttpStatusCode expected)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var actor = actorRole == "Owner" ? owner : (await MemberOfAsync(spaceId, actorRole)).Client;
        var (_, targetId) = await MemberOfAsync(spaceId, "Member");

        var response = await actor.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{targetId}", new { role = "Admin" }, Token);

        Assert.Equal(expected, response.StatusCode);
        var role = (await MembersAsync(owner, spaceId)).Single(m => m.Id == targetId).Role;
        Assert.Equal(expected == HttpStatusCode.NoContent ? "Admin" : "Member", role);
    }

    [Theory]
    [InlineData("Owner", HttpStatusCode.NoContent)]
    [InlineData("Admin", HttpStatusCode.NoContent)]
    [InlineData("Member", HttpStatusCode.Forbidden)]
    public async Task Demoting_an_admin_to_member(string actorRole, HttpStatusCode expected)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var actor = actorRole == "Owner" ? owner : (await MemberOfAsync(spaceId, actorRole)).Client;
        var (_, targetId) = await MemberOfAsync(spaceId, "Admin");

        var response = await actor.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{targetId}", new { role = "Member" }, Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("Owner", HttpStatusCode.NoContent)]
    [InlineData("Admin", HttpStatusCode.NoContent)]
    [InlineData("Member", HttpStatusCode.Forbidden)]
    public async Task Removing_a_member(string actorRole, HttpStatusCode expected)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var actor = actorRole == "Owner" ? owner : (await MemberOfAsync(spaceId, actorRole)).Client;
        var (removed, removedId) = await MemberOfAsync(spaceId, "Member");

        var response = await actor.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{removedId}", Token);

        Assert.Equal(expected, response.StatusCode);
        var stillThere = (await MembersAsync(owner, spaceId)).Any(m => m.Id == removedId);
        Assert.Equal(expected != HttpStatusCode.NoContent, stillThere);
        Assert.Equal(
            stillThere ? HttpStatusCode.OK : HttpStatusCode.NotFound,
            (await removed.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
    }

    [Fact]
    public async Task An_admin_cannot_remove_the_owner()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (admin, _) = await MemberOfAsync(spaceId, "Admin");
        var ownerId = (await MembersAsync(owner, spaceId))[0].Id;

        var response = await admin.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{ownerId}", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Admin")]
    [InlineData("Member")]
    public async Task Removing_yourself_returns_400_and_keeps_you(string role)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (caller, callerId) = role == "Owner"
            ? (owner, (await MembersAsync(owner, spaceId)).Single(m => m.IsYou).Id)
            : await MemberOfAsync(spaceId, role);

        var response = await caller.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{callerId}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(role, (await caller.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Fact]
    public async Task The_owner_hands_over_ownership_and_becomes_an_admin()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, memberId) = await MemberOfAsync(spaceId, "Member");

        var response = await owner.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{memberId}", new { role = "Owner" }, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Admin", (await owner.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
        Assert.Equal("Owner", (await member.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Fact]
    public async Task An_admin_cannot_hand_over_ownership()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (admin, _) = await MemberOfAsync(spaceId, "Admin");
        var (_, memberId) = await MemberOfAsync(spaceId, "Member");

        var response = await admin.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{memberId}", new { role = "Owner" }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Owner", (await owner.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Theory]
    [InlineData("Boss")]
    [InlineData("1")]
    [InlineData("admin")]
    public async Task An_unknown_role_returns_400(string role)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (_, memberId) = await MemberOfAsync(spaceId, "Member");

        var response = await owner.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{memberId}", new { role }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Changing_or_removing_someone_outside_the_space_returns_404()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var stranger = Guid.NewGuid();

        var change = await owner.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{stranger}", new { role = "Admin" }, Token);
        var remove = await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{stranger}", Token);

        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
    }

    [Fact]
    public async Task A_member_of_another_space_cannot_change_or_remove_its_members()
    {
        var (outsider, _) = await OnboardedUserAsync();
        var (owner, spaceId) = await OnboardedUserAsync();
        var (_, memberId) = await MemberOfAsync(spaceId, "Member");

        var change = await outsider.PutAsJsonAsync($"/api/v1/spaces/{spaceId}/members/{memberId}", new { role = "Admin" }, Token);
        var remove = await outsider.DeleteAsync($"/api/v1/spaces/{spaceId}/members/{memberId}", Token);

        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
        Assert.Equal("Member", (await MembersAsync(owner, spaceId)).Single(m => m.Id == memberId).Role);
    }

    [Fact]
    public async Task The_owner_leaving_makes_the_earliest_joined_admin_owner()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var now = DateTimeOffset.UtcNow;
        await MemberOfAsync(spaceId, "Member", now.AddDays(1));
        var (later, _) = await MemberOfAsync(spaceId, "Admin", now.AddDays(3));
        var (earlier, _) = await MemberOfAsync(spaceId, "Admin", now.AddDays(2));

        var response = await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
        Assert.Equal("Owner", (await earlier.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
        Assert.Equal("Admin", (await later.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Fact]
    public async Task The_owner_leaving_without_admins_makes_the_earliest_joined_member_owner()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var now = DateTimeOffset.UtcNow;
        var (later, _) = await MemberOfAsync(spaceId, "Member", now.AddDays(2));
        var (earlier, _) = await MemberOfAsync(spaceId, "Member", now.AddDays(1));

        await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token);

        Assert.Equal("Owner", (await earlier.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
        Assert.Equal("Member", (await later.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Fact]
    public async Task The_owner_leaving_hands_over_to_the_member_they_name()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        await MemberOfAsync(spaceId, "Admin");
        var (named, namedId) = await MemberOfAsync(spaceId, "Member");

        var response = await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me?successorId={namedId}", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("Owner", (await named.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    [Fact]
    public async Task The_owner_cannot_name_a_successor_outside_the_space()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        await MemberOfAsync(spaceId, "Admin");

        var response = await owner.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me?successorId={Guid.NewGuid()}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Owner", (await owner.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Role);
    }

    private static async Task<IReadOnlyList<Member>> MembersAsync(HttpClient client, Guid spaceId) =>
        (await client.GetFromJsonAsync<IReadOnlyList<Member>>($"/api/v1/spaces/{spaceId}/members", Token))!;

    private sealed record Member(Guid Id, string? Name, string? Email, string Role, DateTimeOffset JoinedAt, bool IsYou);
}
