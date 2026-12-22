using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Application;
using TaskHive.Spaces.Infrastructure.Persistence;
using TaskHive.Spaces.ReadModels;

namespace TaskHive.Spaces.Infrastructure;

public static class SpacesModule
{
    public static IServiceCollection AddSpacesModule(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddScoped<ISpacesDbContext>(provider => provider.GetRequiredService<SpacesDbContext>())
            .AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<SpacesDbContext>())
            .AddScoped<IOutboxStore, OutboxStore<SpacesDbContext>>()
            .AddScoped<ISpacesReadContext>(provider => provider.GetRequiredService<SpacesDbContext>())
            .AddScoped<MySpacesProvider>()
            .AddScoped<SpaceRemoval>()
            .AddDbContext<SpacesDbContext>(options => options.UseSqlServer(
                configuration.GetConnectionString("TaskHive"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, SpacesDbContext.Schema)
                    .EnableRetryOnFailure()));
}
