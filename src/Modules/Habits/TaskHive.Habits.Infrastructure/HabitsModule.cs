using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Habits.Infrastructure.Persistence;
using TaskHive.Persistence;
using TaskHive.SharedKernel;

namespace TaskHive.Habits.Infrastructure;

public static class HabitsModule
{
    public static IServiceCollection AddHabitsModule(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<HabitsDbContext>())
            .AddScoped<IOutboxStore, OutboxStore<HabitsDbContext>>()
            .AddDbContext<HabitsDbContext>(options => options.UseSqlServer(
                configuration.GetConnectionString("TaskHive"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, HabitsDbContext.Schema)
                    // A paused free-tier database refuses connections while it resumes.
                    .EnableRetryOnFailure()));
}
