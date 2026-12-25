using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskHive.IntegrationTests.Work;

public abstract class ProjectTestsBase(ApiFixture fixture) : SpaceTestsBase(fixture)
{
    private long _clock = DateTimeOffset.UtcNow.AddMinutes(1).ToUnixTimeMilliseconds();

    protected static object Delete(string table, Guid id) =>
        new { mutationId = Guid.NewGuid(), table, id, delete = "001797238800000:00000:web" };

    protected static async Task<HttpResponseMessage> SendPushAsync(HttpClient client, Guid spaceId, params object[] mutations)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/spaces/{spaceId}/sync/push")
        {
            Content = JsonContent.Create(new { mutations }),
        };
        request.Headers.Add("TaskHive-Sync-Protocol", "1");

        return await client.SendAsync(request, Token);
    }

    protected static async Task<IReadOnlyList<MutationResult>> PushAsync(HttpClient client, Guid spaceId, params object[] mutations)
    {
        using var response = await SendPushAsync(client, spaceId, mutations);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<PushResponse>(Token))!.Results;
    }

    protected static async Task AcceptedAsync(HttpClient client, Guid spaceId, params object[] mutations) =>
        Assert.All(await PushAsync(client, spaceId, mutations), result => Assert.Equal(("accepted", null), (result.Status, result.Reason)));

    protected static async Task<string> RejectedAsync(HttpClient client, Guid spaceId, object mutation)
    {
        var result = Assert.Single(await PushAsync(client, spaceId, mutation));
        Assert.Equal("rejected", result.Status);

        return result.Reason!;
    }

    protected static async Task<Page> PullAsync(HttpClient client, Guid spaceId, string? cursor = null, Guid? projectId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/spaces/{spaceId}/sync/pull?cursor={cursor}&projectId={projectId}");
        request.Headers.Add("TaskHive-Sync-Protocol", "1");
        using var response = await client.SendAsync(request, Token);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<Page>(Token))!;
    }

    protected object Edit(string table, Guid id, object fields)
    {
        var stamp = $"{_clock++:D15}:00000:web";

        return new
        {
            mutationId = Guid.NewGuid(),
            table,
            id,
            fields = JsonSerializer.SerializeToElement(fields).EnumerateObject()
                .ToDictionary(field => field.Name, field => new { value = field.Value, stamp }),
        };
    }

    protected object Membership(Guid id, Guid projectId, Guid person, string role = "Member") =>
        Edit("projectMembers", id, new { projectId, userProfileId = person, role });

    protected object Preference(Guid id, Guid projectId, Guid person, bool favourite) =>
        Edit("projectPreferences", id, new { projectId, userProfileId = person, favourite });

    protected async Task<Guid> CreateProjectAsync(HttpClient client, Guid spaceId, string access = "Open")
    {
        var id = Guid.CreateVersion7();
        await AcceptedAsync(client, spaceId, Edit("projects", id, new { name = "Garden", access }));

        return id;
    }

    protected async Task<Guid> CreateTaskAsync(HttpClient client, Guid spaceId, Guid? projectId = null, Guid? assigneeId = null)
    {
        var id = Guid.CreateVersion7();
        await AcceptedAsync(client, spaceId, assigneeId is null
            ? Edit("tasks", id, new { name = "Water", projectId })
            : Edit("tasks", id, new { name = "Water", projectId, assigneeId }));

        return id;
    }

    protected async Task<Guid> AddMemberAsync(HttpClient manager, Guid spaceId, Guid projectId, Guid person, string role = "Member")
    {
        var id = Guid.CreateVersion7();
        await AcceptedAsync(manager, spaceId, Membership(id, projectId, person, role));

        return id;
    }

    protected sealed record MutationResult(Guid MutationId, string Status, string? Reason);

    protected sealed record PushResponse(IReadOnlyList<MutationResult> Results);

    protected sealed record Row(Guid Id, Dictionary<string, JsonElement> Fields, Dictionary<string, string> Clocks)
    {
        public string? Text(string field) => Fields[field].GetString();

        public Guid Assignee => Fields["assigneeId"].GetGuid();
    }

    protected sealed record Page(
        Dictionary<string, List<Row>> Changes,
        Dictionary<string, List<Guid>> Tombstones,
        Dictionary<string, List<Guid>> Removals,
        string Cursor)
    {
        public List<Row> Rows(string table) => Changes.GetValueOrDefault(table, []);

        public Row Task(Guid id) => Assert.Single(Rows("tasks"), task => task.Id == id);

        public List<Guid> Deleted(string table) => Tombstones.GetValueOrDefault(table, []);

        public List<Guid> Removed(string table) => Removals.GetValueOrDefault(table, []);
    }
}
