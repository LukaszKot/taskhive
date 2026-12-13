using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;

using Microsoft.Data.SqlClient;

using Testcontainers.MsSql;

namespace TaskHive.IntegrationTests;

// SQL Server and the API image built from its Dockerfile, on one Docker
// network, so the image runs exactly as the migrate job does in Azure.
public sealed class SqlServerFixture : IAsyncLifetime
{
    private const string SqlServerAlias = "sql";

    private readonly INetwork network;
    private readonly MsSqlContainer sqlServer;

    public SqlServerFixture()
    {
        network = new NetworkBuilder().Build();
        sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
            .WithNetwork(network)
            .WithNetworkAliases(SqlServerAlias)
            .WithCreateParameterModifier(parameters => parameters.User = "root")
            .Build();
    }

    public INetwork Network => network;

    public IFutureDockerImage ApiImage { get; private set; } = null!;

    // For the tests, from the host.
    public string ConnectionString => sqlServer.GetConnectionString();

    // For a container on the network.
    public string NetworkConnectionString(string database) =>
        new SqlConnectionStringBuilder(sqlServer.GetConnectionString())
        {
            DataSource = $"{SqlServerAlias},{MsSqlBuilder.MsSqlPort}",
            InitialCatalog = database,
        }.ConnectionString;

    public async ValueTask InitializeAsync()
    {
        await network.CreateAsync();
        var startSqlServer = sqlServer.StartAsync();
        ApiImage = await SharedApiImage.GetAsync();
        await startSqlServer;
    }

    public async ValueTask DisposeAsync()
    {
        await sqlServer.DisposeAsync();
        await network.DisposeAsync();
    }
}
