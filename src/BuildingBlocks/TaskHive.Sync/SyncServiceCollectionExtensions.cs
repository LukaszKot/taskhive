using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.SharedKernel;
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
        services.AddSyncTable<TContext, TEntity, TId, SpaceWideRules<TEntity>>(definition);

    public static IServiceCollection AddSyncTable<TContext, TEntity, TId, TRules>(
        this IServiceCollection services,
        SyncTableDefinition<TEntity, TId> definition)
        where TContext : DbContext
        where TEntity : class, ISynced
        where TId : struct
        where TRules : class, ISyncRules<TEntity> =>
        services
            .AddScoped<TRules>()
            .AddScoped<ISyncTable>(provider => new SyncTable<TContext, TEntity, TId>(
                provider.GetRequiredService<TContext>(),
                definition,
                provider.GetRequiredService<TRules>(),
                provider.GetRequiredService<SpaceContext>(),
                provider.GetRequiredService<SyncOptions>()));
}
