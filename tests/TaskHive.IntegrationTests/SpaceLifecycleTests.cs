using System.Net;
using System.Net.Http.Json;

namespace TaskHive.IntegrationTests;

public class SpaceLifecycleTests(ApiFixture fixture) : SpaceTestsBase(fixture), IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Create_adds_a_space_owned_by_the_caller()
    {
        var (client, _) = await OnboardedUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/spaces", new { name = "Work", emoji = "🐝", colour = "Teal" }, Token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<Space>(Token);
        Assert.Equal(new Space(created!.Id, "Work", "Owner", "🐝", "Teal", created.MemberId), created);
        Assert.Equal($"/api/v1/spaces/{created.Id}", response.Headers.Location?.OriginalString);
        Assert.Contains(created, await SpacesOfAsync(client));
        Assert.Equal(created, await client.GetFromJsonAsync<Space>($"/api/v1/spaces/{created.Id}", Token));
    }

    [Fact]
    public async Task Each_of_the_callers_spaces_is_reachable_by_its_route()
    {
        var (client, personal) = await OnboardedUserAsync();
        var work = await CreateSpaceAsync(client, "Work");

        Assert.Equal("Personal", (await client.GetFromJsonAsync<Space>($"/api/v1/spaces/{personal}", Token))!.Name);
        Assert.Equal("Work", (await client.GetFromJsonAsync<Space>($"/api/v1/spaces/{work}", Token))!.Name);
        Assert.Equal(["Personal", "Work"], (await SpacesOfAsync(client)).Select(s => s.Name));
    }

    [Fact]
    public async Task Create_without_a_colour_makes_a_blue_space_without_an_emoji()
    {
        var (client, _) = await OnboardedUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/spaces", new { name = "Work" }, Token);

        var created = await response.Content.ReadFromJsonAsync<Space>(Token);
        Assert.Null(created!.Emoji);
        Assert.Equal("Blue", created.Colour);
    }

    [Theory]
    [InlineData("   ", null, null)]
    [InlineData("Work", "AB", null)]
    [InlineData("Work", null, "Magenta")]
    [InlineData("Work", null, "3")]
    public async Task Create_with_invalid_settings_returns_400(string name, string? emoji, string? colour)
    {
        var (client, _) = await OnboardedUserAsync();

        var response = await client.PostAsJsonAsync("/api/v1/spaces", new { name, emoji, colour }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single(await SpacesOfAsync(client));
    }

    [Fact]
    public async Task Create_before_onboarding_returns_404()
    {
        using var client = await Fixture.CreateClientForAsync(Guid.NewGuid().ToString());

        var response = await client.PostAsJsonAsync("/api/v1/spaces", new { name = "Work" }, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_owner_changes_the_settings()
    {
        var (client, spaceId) = await OnboardedUserAsync();

        var response = await client.PutAsJsonAsync($"/api/v1/spaces/{spaceId}", new { name = "Home", emoji = "🏠", colour = "Green" }, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new Space(spaceId, "Home", "Owner", "🏠", "Green", (await SpacesOfAsync(client)).Single().MemberId);
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<Space>(Token));
        Assert.Equal(expected, await client.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token));
    }

    [Fact]
    public async Task An_admin_changes_the_settings()
    {
        var (_, spaceId) = await OnboardedUserAsync();
        var (admin, _) = await MemberOfAsync(spaceId, "Admin");

        var response = await admin.PutAsJsonAsync($"/api/v1/spaces/{spaceId}", new { name = "Home" }, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task A_member_cannot_change_the_settings()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, _) = await MemberOfAsync(spaceId, "Member");

        var response = await member.PutAsJsonAsync($"/api/v1/spaces/{spaceId}", new { name = "Home" }, Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Personal", (await owner.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Name);
    }

    [Fact]
    public async Task Invalid_settings_return_400_and_change_nothing()
    {
        var (client, spaceId) = await OnboardedUserAsync();

        var response = await client.PutAsJsonAsync($"/api/v1/spaces/{spaceId}", new { name = "Home", emoji = "🏠🏠" }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Personal", (await client.GetFromJsonAsync<Space>($"/api/v1/spaces/{spaceId}", Token))!.Name);
    }

    [Fact]
    public async Task The_only_member_leaving_deletes_the_space()
    {
        var (client, personal) = await OnboardedUserAsync();
        var work = await CreateSpaceAsync(client, "Work");

        var response = await client.DeleteAsync($"/api/v1/spaces/{work}/members/me", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([personal], (await SpacesOfAsync(client)).Select(s => s.Id));
        Assert.Equal(0, await RowsOfSpaceAsync(work));
    }

    [Fact]
    public async Task A_member_leaving_keeps_the_space_for_the_others()
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (member, _) = await MemberOfAsync(spaceId, "Member");

        var response = await member.DeleteAsync($"/api/v1/spaces/{spaceId}/members/me", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await member.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
    }

    [Fact]
    public async Task The_owner_deletes_the_space_for_every_member()
    {
        var (owner, personal) = await OnboardedUserAsync();
        var work = await CreateSpaceAsync(owner, "Work");
        var (member, _) = await MemberOfAsync(work, "Admin");

        var response = await owner.DeleteAsync($"/api/v1/spaces/{work}", Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/v1/spaces/{work}", Token)).StatusCode);
        Assert.Equal([personal], (await SpacesOfAsync(owner)).Select(s => s.Id));
        Assert.DoesNotContain(work, (await SpacesOfAsync(member)).Select(s => s.Id));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Member")]
    public async Task Only_the_owner_can_delete_the_space(string role)
    {
        var (owner, spaceId) = await OnboardedUserAsync();
        var (other, _) = await MemberOfAsync(spaceId, role);

        var response = await other.DeleteAsync($"/api/v1/spaces/{spaceId}", Token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/v1/spaces/{spaceId}", Token)).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_space_leaves_no_row_of_it_in_any_table()
    {
        var (owner, _) = await OnboardedUserAsync();
        var work = await CreateSpaceAsync(owner, "Work");
        await MemberOfAsync(work, "Member");
        Assert.NotEqual(0, await RowsOfSpaceAsync(work));

        await owner.DeleteAsync($"/api/v1/spaces/{work}", Token);

        Assert.Equal(0, await RowsOfSpaceAsync(work));
    }
}
