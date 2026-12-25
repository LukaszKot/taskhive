using Microsoft.EntityFrameworkCore;

using TaskHive.Persistence;
using TaskHive.SharedKernel;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Application;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure.Persistence;

public sealed class WorkDbContext(DbContextOptions<WorkDbContext> options, SpaceContext spaceContext)
    : SpaceScopedDbContext(options, spaceContext), IWorkDbContext
{
    public const string Schema = "work";

    private const string LiveRows = "[IsDeleted] = 0";

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();

    public DbSet<ProjectPreference> ProjectPreferences => Set<ProjectPreference>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<ProjectId>().HaveConversion<ProjectIdConverter>();
        configurationBuilder.Properties<ProjectMemberId>().HaveConversion<ProjectMemberIdConverter>();
        configurationBuilder.Properties<ProjectPreferenceId>().HaveConversion<ProjectPreferenceIdConverter>();
        configurationBuilder.Properties<ProjectName>().HaveConversion<ProjectNameConverter>();
        configurationBuilder.Properties<ProjectPurpose>().HaveConversion<ProjectPurposeConverter>();
        configurationBuilder.Properties<ProjectAccess>().HaveConversion<ProjectAccessConverter>();
        configurationBuilder.Properties<ProjectState>().HaveConversion<ProjectStateConverter>();
        configurationBuilder.Properties<ProjectRole>().HaveConversion<ProjectRoleConverter>();
        configurationBuilder.Properties<TaskId>().HaveConversion<TaskIdConverter>();
        configurationBuilder.Properties<TaskName>().HaveConversion<TaskNameConverter>();
        configurationBuilder.Properties<TaskState>().HaveConversion<TaskStateConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Project>(project =>
        {
            project.Property(p => p.Name).HasMaxLength(ProjectName.MaxLength);
            project.Property(p => p.Purpose).HasMaxLength(ProjectPurpose.MaxLength);
            project.Property(p => p.Colour).HasMaxLength(Colour.MaxLength);
            project.Property(p => p.Access).HasMaxLength(ProjectAccess.MaxLength);
            project.Property(p => p.State).HasMaxLength(ProjectState.MaxLength);
        });

        modelBuilder.Entity<ProjectMember>(member =>
        {
            member.HasOne<Project>().WithMany().HasForeignKey(m => m.ProjectId).OnDelete(DeleteBehavior.Restrict);
            member.HasIndex(m => new { m.ProjectId, m.UserProfileId }).IsUnique().HasFilter(LiveRows);
            member.Property(m => m.Role).HasMaxLength(ProjectRole.MaxLength);
        });

        modelBuilder.Entity<ProjectPreference>(preference =>
        {
            preference.HasOne<Project>().WithMany().HasForeignKey(p => p.ProjectId).OnDelete(DeleteBehavior.Restrict);
            preference.HasIndex(p => new { p.ProjectId, p.UserProfileId }).IsUnique().HasFilter(LiveRows);
        });

        modelBuilder.Entity<TaskItem>(task =>
        {
            task.HasOne<Project>().WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Restrict);
            task.Property(t => t.Name).HasMaxLength(TaskName.MaxLength);
            task.Property(t => t.Status).HasMaxLength(TaskState.MaxLength);
            task.ComplexProperty(t => t.Due, due =>
            {
                due.Property(d => d.Date).HasColumnName("DueDate");
                due.Property(d => d.Time).HasColumnName("DueTime").HasPrecision(0);
            });
        });

        base.OnModelCreating(modelBuilder);
    }
}
