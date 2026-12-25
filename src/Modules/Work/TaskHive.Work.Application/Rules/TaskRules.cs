using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Contracts;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Application.Rules;

public sealed class TaskRules(IWorkDbContext db, ProjectTeams teams, ISpaceMembersProvider spaceMembers) : ISyncRules<TaskItem>
{
    private static readonly string[] EditableFields =
        [SyncFields.Name, SyncFields.AssigneeId, SyncFields.Due, SyncFields.Starred, SyncFields.Status];

    public Expression<Func<TaskItem, bool>> VisibleTo(SyncCaller caller)
    {
        var projects = db.LiveProjectsVisibleTo(caller.MemberId);

        return task => (task.ProjectId == null && task.AssigneeId == caller.MemberId)
            || projects.Any(p => p.Id == task.ProjectId);
    }

    public Task<Result> CanApplyAsync(SyncWrite<TaskItem> write, CancellationToken cancellationToken) => write.IsNew
        ? CanCreateAsync(write, cancellationToken)
        : CanChangeAsync(write, cancellationToken);

    public async Task AppliedAsync(SyncWrite<TaskItem> write, CancellationToken cancellationToken)
    {
        if (write.IsDelete)
        {
            return;
        }

        var task = write.Entity;
        if (write.IsNew)
        {
            task.RecordCreation(write.Caller.MemberId, write.Now);
        }

        if (write.IsNew && !write.HasChangesTo(SyncFields.AssigneeId))
        {
            task.PassTo(write.Caller.MemberId, write.StampOf(SyncFields.Name).Time);
        }

        if (write.HasChangesTo(SyncFields.Status))
        {
            task.RecordStatusChange(write.StampOf(SyncFields.Status));
            await TakeOverIfAssigneeStoppedWorkingAsync(write, cancellationToken);
        }
    }

    private static UserProfileId AssigneeOf(SyncWrite<TaskItem> write) => write.ValueAfter(
        SyncFields.AssigneeId,
        write.IsNew ? write.Caller.MemberId : write.Entity.AssigneeId);

    private static Result AssigneeMustWorkIn(ProjectTeam team, UserProfileId assignee) => team.CanWorkOnTasks(assignee)
        ? Result.Success()
        : Error.Validation("A task's assignee must be a manager or member of its project.");

    private static Result CanChangeSingleTask(SyncWrite<TaskItem> write) => Result.Success()
        .OnSuccessIf(write.Entity.AssigneeId != write.Caller.MemberId, () => TaskItem.NotFound)
        .OnSuccessIf(!write.IsDelete, () => ProjectStaysTheSame(write))
        .OnSuccessIf(
            !write.IsDelete && write.HasChangesTo(SyncFields.AssigneeId),
            () => Error.Validation("A single task stays with its owner."));

    private static Result ProjectStaysTheSame(SyncWrite<TaskItem> write) => write.HasChangesTo(SyncFields.ProjectId)
        ? Error.Validation("A task's project can't change.")
        : Result.Success();

    private async Task<Result> CanCreateAsync(SyncWrite<TaskItem> write, CancellationToken cancellationToken)
    {
        if (!write.HasChangesTo(SyncFields.Name))
        {
            return Error.Validation("A task needs a name.");
        }

        var assignee = AssigneeOf(write);
        if (write.ValueAfter<ProjectId?>(SyncFields.ProjectId, null) is not { } projectId)
        {
            return await spaceMembers.IsMemberAsync(write.Caller.SpaceId.Value, assignee.Value, cancellationToken)
                ? Result.Success()
                : Error.Validation("Only a member of the space can be given a task.");
        }

        var team = await teams.FindVisibleAsync(projectId, write.Caller.MemberId, cancellationToken);

        return team.OnSuccess(found => found
            .CanChangeTasks(write.Caller.MemberId)
            .OnSuccess(() => AssigneeMustWorkIn(found, assignee)));
    }

    private async Task<Result> CanChangeAsync(SyncWrite<TaskItem> write, CancellationToken cancellationToken)
    {
        if (write.Entity.ProjectId is not { } projectId)
        {
            return CanChangeSingleTask(write);
        }

        var actor = write.Caller.MemberId;
        var team = await teams.FindVisibleAsync(projectId, actor, cancellationToken);
        if (!team.IsSuccess)
        {
            return TaskItem.NotFound;
        }

        if (write.IsDelete)
        {
            var isOwnerOrAdmin = await spaceMembers.IsOwnerOrAdminAsync(write.Caller.SpaceId.Value, actor.Value, cancellationToken);

            return team.Value.CanDeleteTask(actor, write.Entity, isOwnerOrAdmin, write.Now);
        }

        return ProjectStaysTheSame(write)
            .OnSuccessIf(write.HasChangesTo(EditableFields), () => team.Value.CanChangeTasks(actor))
            .OnSuccessIf(write.HasChangesTo(SyncFields.AssigneeId), () => AssigneeMustWorkIn(team.Value, AssigneeOf(write)));
    }

    private async Task TakeOverIfAssigneeStoppedWorkingAsync(SyncWrite<TaskItem> write, CancellationToken cancellationToken)
    {
        var task = write.Entity;
        if (task.Status != TaskState.Active || task.ProjectId is not { } projectId)
        {
            return;
        }

        var team = await teams.FindAsync(projectId, cancellationToken);
        if (!team!.CanWorkOnTasks(task.AssigneeId))
        {
            task.PassTo(write.Caller.MemberId, write.StampOf(SyncFields.Status).Time);
        }
    }
}
