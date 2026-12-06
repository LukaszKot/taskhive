using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;

namespace TaskHive.Api.Tests;

// Runs the migrate job's code path (DatabaseMigrator) against a real SQL
// Server, one fresh database per test.
public class DatabaseMigrationTests(WebApplicationFactory<Program> factory, SqlServerFixture sqlServer)
    : IClassFixture<WebApplicationFactory<Program>>, IClassFixture<SqlServerFixture>
{
    [Fact]
    public async Task Migrations_grant_the_API_identity_read_and_write()
    {
        var connectionString = await CreateDatabaseAsync("with_api_user", "CREATE USER [id-taskhive-api] WITHOUT LOGIN;");

        await MigrateAsync(connectionString);

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datareader', N'id-taskhive-api')"));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datawriter', N'id-taskhive-api')"));
    }

    // Local and test databases have no id-taskhive-api user.
    [Fact]
    public async Task Migrations_apply_without_the_API_identity()
    {
        var connectionString = await CreateDatabaseAsync("without_api_user");

        await MigrateAsync(connectionString);

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
    }

    private async Task MigrateAsync(string connectionString)
    {
        await using var app = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:TaskHive", connectionString));

        await DatabaseMigrator.MigrateAsync(app.Services, TestContext.Current.CancellationToken);
    }

    private async Task<string> CreateDatabaseAsync(string name, string? setup = null)
    {
        await ExecuteAsync(sqlServer.ConnectionString, $"CREATE DATABASE [{name}];");

        var connectionString = new SqlConnectionStringBuilder(sqlServer.ConnectionString) { InitialCatalog = name }.ConnectionString;
        if (setup is not null)
        {
            await ExecuteAsync(connectionString, setup);
        }

        return connectionString;
    }

    private static async Task<bool> HasAppliedMigrationsAsync(string connectionString) =>
        await ScalarAsync(connectionString, "SELECT COUNT(*) FROM [habits].[__EFMigrationsHistory]") > 0;

    private static async Task<int> ScalarAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);

        return Convert.ToInt32(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
