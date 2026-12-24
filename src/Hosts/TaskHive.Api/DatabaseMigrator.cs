using Microsoft.EntityFrameworkCore;

using TaskHive.Habits.Infrastructure.Persistence;
using TaskHive.Spaces.Infrastructure.Persistence;
using TaskHive.Work.Infrastructure.Persistence;

namespace TaskHive.Api;

// Applies every module's migrations. The caj-taskhive-migrate job runs this
// before each API rollout (ADR-0004); the API itself never migrates.
public static class DatabaseMigrator
{
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<HabitsDbContext>().Database.MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<SpacesDbContext>().Database.MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<WorkDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
