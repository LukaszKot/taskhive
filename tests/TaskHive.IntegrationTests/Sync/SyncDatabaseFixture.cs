using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;

using Testcontainers.MsSql;

namespace TaskHive.IntegrationTests.Sync;

public sealed class SyncDatabaseFixture : IAsyncLifetime
{
    public const int PageSize = 3;

    private const string Database = "synctest";

    private readonly MsSqlContainer sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .WithCreateParameterModifier(parameters => parameters.User = "root")
        .Build();

    public ManualTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));

    public ServiceProvider Services { get; private set; } = null!;

    public string ConnectionString => new SqlConnectionStringBuilder(sqlServer.GetConnectionString()) { InitialCatalog = Database }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await sqlServer.StartAsync();

        await using (var connection = new SqlConnection(sqlServer.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = new SqlCommand(
                $"CREATE DATABASE [{Database}]; ALTER DATABASE [{Database}] SET READ_COMMITTED_SNAPSHOT ON;",
                connection);
            await command.ExecuteNonQueryAsync();
        }

        Services = new ServiceCollection()
            .AddSingleton<TimeProvider>(Clock)
            .AddScoped<SpaceContext>()
            .AddDbContext<SyncTestDbContext>(options => options.UseSqlServer(ConnectionString))
            .AddSync(options => options.PageSize = PageSize)
            .AddSyncTable<SyncTestDbContext, TestNote, TestNoteId>(TestNote.Sync)
            .AddSyncTable<SyncTestDbContext, TestTag, TestTagId>(TestTag.Sync)
            .BuildServiceProvider();

        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SyncTestDbContext>().Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        await sqlServer.DisposeAsync();
    }

    public AsyncServiceScope ScopeFor(SpaceId spaceId)
    {
        var scope = Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SpaceContext>().Enter(spaceId);

        return scope;
    }
}

public sealed class ManualTimeProvider(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
}
