using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace TaskHive.IntegrationTests;

public class CrossSpaceIsolationTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    public static TheoryData<string, string, string?> SpaceEndpoints => new()
    {
        { "GET", "/api/v1/spaces/{spaceId}", null },
        { "GET", "/api/v1/spaces/{spaceId}/sync/pull", null },
        { "POST", "/api/v1/spaces/{spaceId}/sync/push", """{ "mutations": [] }""" },
        { "PUT", "/api/v1/spaces/{spaceId}", """{ "name": "Renamed", "emoji": "🐝", "colour": "Teal" }""" },
        { "GET", "/api/v1/spaces/{spaceId}/members", null },
        { "DELETE", "/api/v1/spaces/{spaceId}/members/me", null },
        { "DELETE", "/api/v1/spaces/{spaceId}", null },
    };

    [Theory]
    [MemberData(nameof(SpaceEndpoints))]
    public async Task A_member_of_another_space_gets_404_and_changes_nothing(string method, string path, string? body)
    {
        using var userA = await OnboardedClientAsync();
        using var userB = await OnboardedClientAsync();
        var spaceB = await SpaceIdOfAsync(userB);
        var before = await SpaceAsync(userB, spaceB);

        var response = await SendAsync(userA, method, path, spaceB, body);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, await SpaceAsync(userB, spaceB));
    }

    [Theory]
    [MemberData(nameof(SpaceEndpoints))]
    public async Task An_unknown_space_gets_404(string method, string path, string? body)
    {
        using var user = await OnboardedClientAsync();

        var response = await SendAsync(user, method, path, Guid.NewGuid(), body);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(SpaceEndpoints))]
    public async Task A_member_of_the_space_gets_through(string method, string path, string? body)
    {
        using var user = await OnboardedClientAsync();

        var response = await SendAsync(user, method, path, await SpaceIdOfAsync(user), body);

        Assert.True(response.IsSuccessStatusCode, $"{method} {path} returned {response.StatusCode}.");
    }

    private async Task<HttpClient> OnboardedClientAsync()
    {
        var client = await fixture.CreateClientForAsync(Guid.NewGuid().ToString());
        var response = await client.PostAsync("/api/v1/me", null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();

        return client;
    }

    private static async Task<Guid> SpaceIdOfAsync(HttpClient client)
    {
        var me = await client.GetFromJsonAsync<Me>("/api/v1/me", TestContext.Current.CancellationToken);

        return Assert.Single(me!.Spaces).Id;
    }

    private static Task<string> SpaceAsync(HttpClient client, Guid spaceId) =>
        client.GetStringAsync($"/api/v1/spaces/{spaceId}", TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string path, Guid spaceId, string? body)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path.Replace("{spaceId}", spaceId.ToString(), StringComparison.Ordinal))
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("TaskHive-Sync-Protocol", "1");

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record Me(IReadOnlyList<MySpace> Spaces);

    private sealed record MySpace(Guid Id);
}
