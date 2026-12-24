using System.Linq.Expressions;

using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application.Rules;

internal static class ProjectVisibility
{
    public static Expression<Func<Project, bool>> VisibleTo(this IWorkDbContext db, UserProfileId person) =>
        project => project.Access == ProjectAccess.Open
            || db.ProjectMembers.Any(m => m.ProjectId == project.Id && m.UserProfileId == person && !m.IsDeleted);

    public static IQueryable<Project> LiveProjectsVisibleTo(this IWorkDbContext db, UserProfileId person) =>
        db.Projects.Where(project => !project.IsDeleted).Where(db.VisibleTo(person));
}
