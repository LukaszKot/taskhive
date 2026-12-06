using DotNet.Testcontainers.Builders;

using Microsoft.Data.SqlClient;

namespace TaskHive.IntegrationTests;

// Runs the API image with `migrate`, as caj-taskhive-migrate does (ADR-0004),
// against SQL Server in Docker. One fresh database per test.
public class DatabaseMigrationTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    [Fact]
    public async Task Migrate_grants_the_API_identity_read_and_write()
    {
        var connectionString = await CreateDatabaseAsync("with_api_user", "CREATE USER [id-taskhive-api] WITHOUT LOGIN;");

        Assert.Equal(0, await RunMigrateAsync(fixture.NetworkConnectionString("with_api_user")));

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datareader', N'id-taskhive-api')"));
        Assert.Equal(1, await ScalarAsync(connectionString, "SELECT IS_ROLEMEMBER(N'db_datawriter', N'id-taskhive-api')"));
    }

    // Local and test databases have no id-taskhive-api user.
    [Fact]
    public async Task Migrate_applies_without_the_API_identity()
    {
        var connectionString = await CreateDatabaseAsync("without_api_user");

        Assert.Equal(0, await RunMigrateAsync(fixture.NetworkConnectionString("without_api_user")));

        Assert.True(await HasAppliedMigrationsAsync(connectionString));
    }

    // CI stops the deploy on a failed execution, which needs a non-zero exit.
    [Fact]
    public async Task Migrate_exits_non_zero_when_it_cannot_migrate()
    {
        await CreateDatabaseAsync("wrong_password");
        var connectionString = new SqlConnectionStringBuilder(fixture.NetworkConnectionString("wrong_password"))
        {
            Password = "not-the-password",
        }.ConnectionString;

        Assert.NotEqual(0, await RunMigrateAsync(connectionString));
    }

    private async Task<long> RunMigrateAsync(string connectionString)
    {
        await using var migrate = new ContainerBuilder(fixture.ApiImage)
            .WithNetwork(fixture.Network)
            .WithCommand("migrate")
            .WithEnvironment("ConnectionStrings__TaskHive", connectionString)
            .Build();

        await migrate.StartAsync(TestContext.Current.CancellationToken);

        return await migrate.GetExitCodeAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string> CreateDatabaseAsync(string name, string? setup = null)
    {
        await ExecuteAsync(fixture.ConnectionString, $"CREATE DATABASE [{name}];");

        var connectionString = new SqlConnectionStringBuilder(fixture.ConnectionString) { InitialCatalog = name }.ConnectionString;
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
