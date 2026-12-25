using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;

namespace TaskHive.Work.Application;

public interface IWorkDbContext : IUnitOfWork
{
    DbSet<Project> Projects { get; }

    DbSet<TaskItem> Tasks { get; }

    DbSet<ProjectMember> ProjectMembers { get; }

    DbSet<ProjectPreference> ProjectPreferences { get; }
}
