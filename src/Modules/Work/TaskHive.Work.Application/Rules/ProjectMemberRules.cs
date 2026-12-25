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

public sealed class ProjectMemberRules(IWorkDbContext db, ProjectTeams teams, TaskAssignments assignments, ISpaceMembersProvider spaceMembers)
    : ISyncRules<ProjectMember>
{
    public Expression<Func<ProjectMember, bool>> VisibleTo(SyncCaller caller)
    {
        var projects = db.LiveProjectsVisibleTo(caller.MemberId);

        return member => projects.Any(p => p.Id == member.ProjectId);
    }

    public async Task<Result> CanApplyAsync(SyncWrite<ProjectMember> write, CancellationToken cancellationToken)
    {
        var projectId = write.IsNew ? write.ValueAfter(SyncFields.ProjectId, write.Entity.ProjectId) : write.Entity.ProjectId;
        var team = await teams.FindVisibleAsync(projectId, write.Caller.MemberId, cancellationToken);

        return await team
            .OnSuccess(found => TeamAllows(write, found))
            .OnSuccessIfAsync(write.IsNew, () => MustBeSpaceMemberAsync(write, cancellationToken));
    }

    public async Task AppliedAsync(SyncWrite<ProjectMember> write, CancellationToken cancellationToken)
    {
        var team = await teams.FindAsync(write.Entity.ProjectId, cancellationToken);
        if (write.IsNew || write.IsDelete)
        {
            await teams.TouchAsync(team!.Project, cancellationToken);
        }
        else if (write.HasChangesTo(SyncFields.Role))
        {
            team!.Project.Touch();
        }

        var member = write.Entity;
        if (write.IsDelete || (!write.IsNew && !team!.CanWorkOnTasks(member.UserProfileId)))
        {
            await assignments.PassOnAsync(
                member.ProjectId,
                member.UserProfileId,
                team!.ManagerToTakeOver(write.Caller.MemberId),
                write.Now,
                cancellationToken);
        }
    }

    private static Result TeamAllows(SyncWrite<ProjectMember> write, ProjectTeam team)
    {
        var actor = write.Caller.MemberId;
        var member = write.Entity;
        var isUpdate = !write.IsNew && !write.IsDelete;

        return Result.Success()
            .OnSuccessIf(write.IsNew, () => TeamAllowsAdding(write, team))
            .OnSuccessIf(write.IsDelete, () => team.CanRemove(actor, member.UserProfileId))
            .OnSuccessIf(
                isUpdate && write.HasChangesTo(SyncFields.ProjectId, SyncFields.UserProfileId),
                () => Error.Validation("A project member's project and person can't change."))
            .OnSuccessIf(
                isUpdate && write.HasChangesTo(SyncFields.Role),
                () => team.CanChangeRole(actor, member.UserProfileId, write.ValueAfter(SyncFields.Role, member.Role)));
    }

    private static Result TeamAllowsAdding(SyncWrite<ProjectMember> write, ProjectTeam team)
    {
        var isComplete = write.HasChangesTo(SyncFields.UserProfileId) && write.HasChangesTo(SyncFields.Role);

        return Result.Success()
            .OnSuccessIf(!isComplete, () => Error.Validation("A project member needs a person and a role."))
            .OnSuccess(() => team.CanAdd(
                write.Caller.MemberId,
                PersonOf(write),
                write.ValueAfter<ProjectRole>(SyncFields.Role, null!)));
    }

    private static UserProfileId PersonOf(SyncWrite<ProjectMember> write) =>
        write.ValueAfter(SyncFields.UserProfileId, write.Entity.UserProfileId);

    private async Task<Result> MustBeSpaceMemberAsync(SyncWrite<ProjectMember> write, CancellationToken cancellationToken) =>
        await spaceMembers.IsMemberAsync(write.Caller.SpaceId.Value, PersonOf(write).Value, cancellationToken)
            ? Result.Success()
            : Error.Validation("Only members of the space can be added to a project.");
}
