namespace TaskHive.Api;

public static class DatabaseMigrator
{
    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
