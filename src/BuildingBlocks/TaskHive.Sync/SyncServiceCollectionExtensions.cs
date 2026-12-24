using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public static class SyncServiceCollectionExtensions
{
    public static IServiceCollection AddSync(this IServiceCollection services, Action<SyncOptions>? configure = null)
    {
        var options = new SyncOptions();
        configure?.Invoke(options);

        return services.AddSingleton(options);
    }

    public static IServiceCollection AddSyncTable<TContext, TEntity, TId>(
        this IServiceCollection services,
        SyncTableDefinition<TEntity, TId> definition)
        where TContext : DbContext
        where TEntity : class, ISynced
        where TId : struct =>
        services.AddScoped<ISyncTable>(provider =>
            new SyncTable<TContext, TEntity, TId>(provider.GetRequiredService<TContext>(), definition));

    public static IServiceCollection AddSyncTable<TContext, TEntity, TId, TRules>(
        this IServiceCollection services,
        SyncTableDefinition<TEntity, TId> definition)
        where TContext : DbContext
        where TEntity : class, ISynced
        where TId : struct
        where TRules : class, ISyncRules<TEntity> =>
        services.AddScoped<TRules>().AddSyncTable<TContext, TEntity, TId>(definition);
}
