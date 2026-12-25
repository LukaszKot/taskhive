using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TaskHive.Messaging;
using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.Spaces.Contracts;
using TaskHive.Sync;
using TaskHive.Work.Application;
using TaskHive.Work.Application.Events;
using TaskHive.Work.Application.Rules;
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
            .AddScoped<ISpaceDataEraser, WorkDataEraser>()
            .AddScoped<ProjectTeams>()
            .AddScoped<TaskAssignments>()
            .AddSyncTable<WorkDbContext, Project, ProjectId, ProjectRules>(ProjectSyncTables.Projects)
            .AddSyncTable<WorkDbContext, ProjectMember, ProjectMemberId, ProjectMemberRules>(ProjectSyncTables.ProjectMembers)
            .AddSyncTable<WorkDbContext, ProjectPreference, ProjectPreferenceId, ProjectPreferenceRules>(ProjectSyncTables.ProjectPreferences)
            .AddSyncTable<WorkDbContext, TaskItem, TaskId, TaskRules>(TaskSyncTables.Tasks)
            .AddIntegrationEventHandler<MemberLeftSpace, MemberDepartureHandler, WorkDbContext>()
            .AddIntegrationEventHandler<MemberRemovedFromSpace, MemberDepartureHandler, WorkDbContext>()
            .AddDbContext<WorkDbContext>(options => options.UseSqlServer(
                configuration.GetConnectionString("TaskHive"),
                sql => sql
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, WorkDbContext.Schema)
                    .EnableRetryOnFailure()));
}
