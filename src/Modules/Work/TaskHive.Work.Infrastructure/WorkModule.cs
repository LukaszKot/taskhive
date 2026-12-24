using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.Sync;
using TaskHive.Work.Application;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;
using TaskHive.Work.Infrastructure.Persistence;

namespace TaskHive.Work.Infrastructure;

public static class WorkModule
{
    public static IServiceCollection AddWorkModule(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddScoped<IWorkDbContext>(provider => provider.GetRequiredService<WorkDbContext>())
            .AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<WorkDbContext>())
            .AddScoped<IOutboxStore, OutboxStore<WorkDbContext>>()
            .AddSyncTable<WorkDbContext, Project, ProjectId>(ProjectSyncTables.Projects)
            .AddSyncTable<WorkDbContext, ProjectMember, ProjectMemberId>(ProjectSyncTables.ProjectMembers)
            .AddSyncTable<WorkDbContext, ProjectPreference, ProjectPreferenceId>(ProjectSyncTables.ProjectPreferences)
            .AddDbContext<WorkDbContext>(options => options.UseSqlServer(
                configuration.GetConnectionString("TaskHive"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, WorkDbContext.Schema)
                    .EnableRetryOnFailure()));
}
