using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application;

public sealed class ProjectTeams(IWorkDbContext db)
{
    public async Task<ProjectTeam?> FindAsync(ProjectId id, CancellationToken cancellationToken)
    {
        await db.Projects.Where(p => p.Id == id).LoadAsync(cancellationToken);
        var project = db.Projects.Local.SingleOrDefault(p => p.Id == id && !p.IsDeleted);
        if (project is null)
        {
            return null;
        }

        await db.ProjectMembers.Where(m => m.ProjectId == id).LoadAsync(cancellationToken);

        return new ProjectTeam(project, [.. db.ProjectMembers.Local.Where(m => m.ProjectId == id && !m.IsDeleted)]);
    }

    public async Task<Result<ProjectTeam>> FindVisibleAsync(ProjectId id, UserProfileId person, CancellationToken cancellationToken) =>
        await FindAsync(id, cancellationToken) is { } team && team.CanSee(person) ? team : ProjectTeam.NotFound;

    public async Task<IReadOnlyList<ProjectPreference>> PreferencesOfAsync(ProjectId id, CancellationToken cancellationToken)
    {
        await db.ProjectPreferences.Where(p => p.ProjectId == id).LoadAsync(cancellationToken);

        return [.. db.ProjectPreferences.Local.Where(p => p.ProjectId == id && !p.IsDeleted)];
    }

    public async Task TouchAsync(Project project, CancellationToken cancellationToken)
    {
        project.Touch();
        await db.ProjectMembers.Where(m => m.ProjectId == project.Id).LoadAsync(cancellationToken);
        foreach (var member in db.ProjectMembers.Local.Where(m => m.ProjectId == project.Id && !m.IsDeleted))
        {
            member.Touch();
        }

        foreach (var preference in await PreferencesOfAsync(project.Id, cancellationToken))
        {
            preference.Touch();
        }
    }
}
