using Microsoft.Data.SqlClient;

namespace TaskHive.Api;

internal static class SqlConnectionDefaults
{
    public const int MinimumConnectTimeoutSeconds = 60;

    public static string? WithMinimumConnectTimeout(string? connectionString)
    {
        if (connectionString is null)
        {
            return null;
        }

        var builder = new SqlConnectionStringBuilder(connectionString);
        builder.ConnectTimeout = Math.Max(builder.ConnectTimeout, MinimumConnectTimeoutSeconds);

        return builder.ConnectionString;
    }
}
