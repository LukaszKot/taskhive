using System.Net;
using System.Net.Http.Json;
using System.Text;

namespace TaskHive.IntegrationTests.Sync;

public class SyncEndpointTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    private const string ProtocolHeader = "TaskHive-Sync-Protocol";

    [Theory]
    [InlineData(null)]
    [InlineData("2")]
    [InlineData("one")]
    public async Task An_unsupported_protocol_version_gets_426(string? version)
    {
        var (client, spaceId) = await OnboardedAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/spaces/{spaceId}/sync/pull");
        if (version is not null)
        {
            request.Headers.Add(ProtocolHeader, version);
        }

        var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.UpgradeRequired, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_new_space_pulls_an_empty_page()
    {
        var (client, spaceId) = await OnboardedAsync();

        var response = await SendAsync(client, HttpMethod.Get, $"/api/v1/spaces/{spaceId}/sync/pull", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<Page>(TestContext.Current.CancellationToken);
        Assert.Empty(page!.Changes);
        Assert.Empty(page.Tombstones);
        Assert.Empty(page.Removals);
        Assert.False(page.HasMore);
        Assert.False(string.IsNullOrEmpty(page.Cursor));
    }

    [Fact]
    public async Task A_malformed_cursor_gets_400()
    {
        var (client, spaceId) = await OnboardedAsync();

        var response = await SendAsync(client, HttpMethod.Get, $"/api/v1/spaces/{spaceId}/sync/pull?cursor=nonsense", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_push_to_an_unknown_table_is_rejected_with_a_reason()
    {
        var (client, spaceId) = await OnboardedAsync();
        var mutationId = Guid.NewGuid();
        var body = $$"""
            { "mutations": [ { "mutationId": "{{mutationId}}", "table": "nothing", "id": "{{Guid.NewGuid()}}",
              "fields": { "name": { "value": "x", "stamp": "001797238800000:00000:web" } } } ] }
            """;

        var response = await SendAsync(client, HttpMethod.Post, $"/api/v1/spaces/{spaceId}/sync/push", body);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = Assert.Single((await response.Content.ReadFromJsonAsync<Push>(TestContext.Current.CancellationToken))!.Results);
        Assert.Equal(mutationId, result.MutationId);
        Assert.Equal("rejected", result.Status);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }

    private async Task<(HttpClient Client, Guid SpaceId)> OnboardedAsync()
    {
        var client = await fixture.CreateClientForAsync(Guid.NewGuid().ToString());
        var response = await client.PostAsync("/api/v1/me", null, TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        var me = await response.Content.ReadFromJsonAsync<Me>(TestContext.Current.CancellationToken);

        return (client, Assert.Single(me!.Spaces).Id);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, string? body)
    {
        var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add(ProtocolHeader, "1");

        return client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private sealed record Me(IReadOnlyList<MySpace> Spaces);

    private sealed record MySpace(Guid Id);

    private sealed record Page(Dictionary<string, object> Changes, Dictionary<string, object> Tombstones, Dictionary<string, object> Removals, string Cursor, bool HasMore);

    private sealed record Push(IReadOnlyList<MutationResult> Results);

    private sealed record MutationResult(Guid MutationId, string Status, string? Reason);
}
