using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel.Results;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application.Rules;

public sealed class ProjectRules(IWorkDbContext db, ProjectTeams teams) : ISyncRules<Project>
{
    public Expression<Func<Project, bool>> VisibleTo(SyncCaller caller) => db.VisibleTo(caller.MemberId);

    public async Task<Result> CanApplyAsync(SyncWrite<Project> write, CancellationToken cancellationToken)
    {
        var project = write.Entity;
        if (write.IsNew)
        {
            return write.HasChangesTo(SyncFields.Name) ? Result.Success() : Error.Validation("A project needs a name.");
        }

        var team = await teams.FindVisibleAsync(project.Id, write.Caller.MemberId, cancellationToken);

        return team.OnSuccess(found => write.IsDelete
            ? found.CanDelete(write.Caller.MemberId)
            : found.CanEdit(
                write.Caller.MemberId,
                write.HasChangesTo(SyncFields.Name, SyncFields.Purpose, SyncFields.Colour),
                write.ValueAfter<ProjectAccess?>(SyncFields.Access, null),
                write.ValueAfter<ProjectState?>(SyncFields.State, null)));
    }

    public async Task AppliedAsync(SyncWrite<Project> write, CancellationToken cancellationToken)
    {
        var project = write.Entity;
        if (write.IsNew)
        {
            db.ProjectMembers.Add(ProjectMember.CreateManager(project.Id, write.Caller.MemberId, write.Now));
        }
        else if (write.IsDelete)
        {
            await DeleteRowsOfAsync(write, cancellationToken);
        }
        else if (write.HasChangesTo(SyncFields.Access))
        {
            await teams.TouchAsync(project, cancellationToken);
        }
    }

    private async Task DeleteRowsOfAsync(SyncWrite<Project> write, CancellationToken cancellationToken)
    {
        var id = write.Entity.Id;
        await db.ProjectMembers.Where(m => m.ProjectId == id).LoadAsync(cancellationToken);
        foreach (var member in db.ProjectMembers.Local.Where(m => m.ProjectId == id && !m.IsDeleted))
        {
            member.MarkDeleted(write.Now);
        }

        foreach (var preference in await teams.PreferencesOfAsync(id, cancellationToken))
        {
            preference.MarkDeleted(write.Now);
        }

        await db.Tasks.Where(t => t.ProjectId == id).LoadAsync(cancellationToken);
        foreach (var task in db.Tasks.Local.Where(t => t.ProjectId == id && !t.IsDeleted))
        {
            task.MarkDeleted(write.Now);
        }
    }
}
