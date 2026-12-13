using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TaskHive.IntegrationTests;

public class MeEndpointTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task Without_a_token_returns_401()
    {
        using var client = fixture.CreateClient();

        var response = await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task With_a_token_for_another_audience_returns_401()
    {
        var response = await GetMeAsync(await fixture.TokenForAnotherAudienceAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Without_the_access_as_user_scope_returns_403()
    {
        var response = await GetMeAsync(await fixture.TokenWithoutScopeAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Returns_the_signed_in_user()
    {
        var response = await GetMeAsync(await fixture.ValidTokenAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken);
        Assert.Equal(ApiFixture.UserId, me!.Id);
        Assert.Equal(ApiFixture.UserName, me.Name);
        Assert.Equal(ApiFixture.UserEmail, me.Email);
    }

    [Fact]
    public async Task Get_before_onboarding_returns_no_spaces_and_creates_none()
    {
        using var client = await fixture.CreateClientForAsync(NewUserId());

        var first = await GetMeAsync(client);
        var second = await GetMeAsync(client);

        Assert.Empty(first.Spaces);
        Assert.Empty(second.Spaces);
    }

    [Fact]
    public async Task Post_creates_a_personal_space_owned_by_the_user()
    {
        using var client = await fixture.CreateClientForAsync(NewUserId());

        var response = await client.PostAsync("/api/v1/me", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var posted = await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken);
        var space = Assert.Single(posted!.Spaces);
        Assert.Equal("Personal", space.Name);
        Assert.Equal("Owner", space.Role);
        Assert.Equal(posted.Spaces, (await GetMeAsync(client)).Spaces);
    }

    [Fact]
    public async Task Post_again_keeps_the_one_space()
    {
        using var client = await fixture.CreateClientForAsync(NewUserId());

        var first = await PostMeAsync(client);
        var second = await PostMeAsync(client);

        Assert.Equal(Assert.Single(first.Spaces), Assert.Single(second.Spaces));
    }

    [Fact]
    public async Task Concurrent_posts_create_one_space_and_report_conflicts()
    {
        var userId = NewUserId();
        var clients = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => fixture.CreateClientForAsync(userId)));

        var responses = await Task.WhenAll(clients.Select(client =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/me");
            request.Headers.Add("Origin", ApiFixture.AllowedOrigin);
            return client.SendAsync(request, TestContext.Current.CancellationToken);
        }));

        Assert.All(responses, response => Assert.Contains(response.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var conflict in responses.Where(response => response.StatusCode == HttpStatusCode.Conflict))
        {
            Assert.Equal("application/problem+json", conflict.Content.Headers.ContentType?.MediaType);
            Assert.Equal(ApiFixture.AllowedOrigin, Assert.Single(conflict.Headers.GetValues("Access-Control-Allow-Origin")));
        }

        Assert.Single((await GetMeAsync(clients[0])).Spaces);
        foreach (var client in clients)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task Post_ignores_a_body()
    {
        using var client = await fixture.CreateClientForAsync(NewUserId());
        var otherSpaceId = Guid.NewGuid();

        var response = await client.PostAsJsonAsync(
            "/api/v1/me",
            new { spaces = new[] { new { id = otherSpaceId, name = "Injected", role = "Owner" } } },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var space = Assert.Single((await GetMeAsync(client)).Spaces);
        Assert.NotEqual(otherSpaceId, space.Id);
        Assert.Equal("Personal", space.Name);
    }

    [Fact]
    public async Task Allows_the_web_app_origin()
    {
        using var client = fixture.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/me");
        request.Headers.Add("Origin", ApiFixture.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(
            ApiFixture.AllowedOrigin,
            Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    private static string NewUserId() => Guid.NewGuid().ToString();

    private async Task<HttpResponseMessage> GetMeAsync(string token)
    {
        using var client = fixture.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.GetAsync("/api/v1/me", TestContext.Current.CancellationToken);
    }

    private static async Task<Me> GetMeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me>("/api/v1/me", TestContext.Current.CancellationToken))!;

    private static async Task<Me> PostMeAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/v1/me", null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken))!;
    }

    private sealed record Me(string Id, string Name, string Email, IReadOnlyList<MySpace> Spaces);

    private sealed record MySpace(Guid Id, string Name, string Role);
}
