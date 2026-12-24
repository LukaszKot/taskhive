using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application.Rules;

public sealed class ProjectMemberRules(IWorkDbContext db, ProjectTeams teams, ISpaceMembersProvider spaceMembers) : ISyncRules<ProjectMember>
{
    public Expression<Func<ProjectMember, bool>> VisibleTo(SyncCaller caller)
    {
        var projects = db.LiveProjectsVisibleTo(caller.MemberId);

        return member => projects.Any(p => p.Id == member.ProjectId);
    }

    public async Task<Result> CheckAsync(SyncWrite<ProjectMember> write, CancellationToken cancellationToken)
    {
        var member = write.Entity;
        var actor = write.Caller.MemberId;
        var projectId = write.IsNew ? write.ValueAfter(SyncFields.ProjectId, member.ProjectId) : member.ProjectId;
        var team = await teams.FindAsync(projectId, cancellationToken);
        if (team is null || !team.CanSee(actor))
        {
            return ProjectTeam.NotFound;
        }

        if (write.IsNew)
        {
            return await CheckAddAsync(write, team, cancellationToken);
        }

        if (write.IsDelete)
        {
            return team.CheckRemove(actor, member.UserProfileId);
        }

        if (write.Changes(SyncFields.ProjectId, SyncFields.UserProfileId))
        {
            return Error.Validation("A project member's project and person can't change.");
        }

        return write.Changes(SyncFields.Role)
            ? team.CheckRoleChange(actor, member.UserProfileId, write.ValueAfter(SyncFields.Role, member.Role))
            : Result.Success();
    }

    public async Task AppliedAsync(SyncWrite<ProjectMember> write, CancellationToken cancellationToken)
    {
        var team = await teams.FindAsync(write.Entity.ProjectId, cancellationToken);
        if (write.IsNew || write.IsDelete)
        {
            await teams.TouchAsync(team!.Project, cancellationToken);
        }
        else if (write.Changes(SyncFields.Role))
        {
            team!.Project.Touch();
        }
    }

    private async Task<Result> CheckAddAsync(SyncWrite<ProjectMember> write, ProjectTeam team, CancellationToken cancellationToken)
    {
        if (!write.Changes(SyncFields.UserProfileId) || !write.Changes(SyncFields.Role))
        {
            return Error.Validation("A project member needs a person and a role.");
        }

        var person = write.ValueAfter(SyncFields.UserProfileId, default(UserProfileId));
        var result = team.CheckAdd(write.Caller.MemberId, person, write.ValueAfter<ProjectRole>(SyncFields.Role, null!));
        if (!result.IsSuccess)
        {
            return result;
        }

        return await spaceMembers.IsMemberAsync(write.Caller.SpaceId.Value, person.Value, cancellationToken)
            ? Result.Success()
            : Error.Validation("Only members of the space can be added to a project.");
    }
}
