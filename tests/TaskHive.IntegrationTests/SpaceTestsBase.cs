using System.Net.Http.Json;

using Microsoft.Data.SqlClient;

namespace TaskHive.IntegrationTests;

public abstract class SpaceTestsBase(ApiFixture fixture)
{
    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected ApiFixture Fixture => fixture;

    protected async Task<(HttpClient Client, Guid PersonalSpaceId)> OnboardedUserAsync(string? userId = null)
    {
        var client = await fixture.CreateClientForAsync(userId ?? Guid.NewGuid().ToString());
        var response = await client.PostAsync("/api/v1/me", null, Token);
        response.EnsureSuccessStatusCode();

        return (client, Assert.Single(await SpacesOfAsync(client)).Id);
    }

    protected async Task<(HttpClient Client, Guid MemberId)> MemberOfAsync(Guid spaceId, string role, DateTimeOffset? joinedAt = null)
    {
        var userId = Guid.NewGuid().ToString();
        var (client, _) = await OnboardedUserAsync(userId);

        await using var connection = new SqlConnection(fixture.DatabaseConnectionString);
        await connection.OpenAsync(Token);
        await using var command = new SqlCommand(
            """
            INSERT INTO spaces.Memberships (SpaceId, UserProfileId, Role, JoinedAt)
            OUTPUT inserted.UserProfileId
            SELECT @spaceId, Id, @role, @joinedAt FROM spaces.UserProfiles WHERE ExternalId = @userId;
            """,
            connection);
        command.Parameters.AddWithValue("@spaceId", spaceId);
        command.Parameters.AddWithValue("@role", role);
        command.Parameters.AddWithValue("@joinedAt", joinedAt ?? DateTimeOffset.UtcNow);
        command.Parameters.AddWithValue("@userId", userId);

        return (client, (Guid)(await command.ExecuteScalarAsync(Token))!);
    }

    protected static async Task<Guid> CreateSpaceAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync("/api/v1/spaces", new { name }, Token);
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<Space>(Token))!.Id;
    }

    protected static async Task<IReadOnlyList<Space>> SpacesOfAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<Me>("/api/v1/me", Token))!.Spaces;

    protected async Task<int> RowsOfSpaceAsync(Guid spaceId)
    {
        await using var connection = new SqlConnection(fixture.DatabaseConnectionString);
        await connection.OpenAsync(Token);

        var tables = new List<string> { "[spaces].[Spaces] WHERE [Id] = @spaceId" };
        await using (var columns = new SqlCommand(
            """
            SELECT QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)
            FROM INFORMATION_SCHEMA.COLUMNS c
            JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
            WHERE c.COLUMN_NAME = 'SpaceId' AND t.TABLE_TYPE = 'BASE TABLE';
            """,
            connection))
        await using (var reader = await columns.ExecuteReaderAsync(Token))
        {
            while (await reader.ReadAsync(Token))
            {
                tables.Add($"{reader.GetString(0)} WHERE [SpaceId] = @spaceId");
            }
        }

        var rows = 0;
        foreach (var table in tables)
        {
            await using var count = new SqlCommand($"SELECT COUNT(*) FROM {table};", connection);
            count.Parameters.AddWithValue("@spaceId", spaceId);
            rows += (int)(await count.ExecuteScalarAsync(Token))!;
        }

        return rows;
    }

    protected sealed record Me(IReadOnlyList<Space> Spaces);

    protected sealed record Space(Guid Id, string Name, string Role, string? Emoji, string Colour, Guid MemberId);
}
