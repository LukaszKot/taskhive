using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Sync;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Infrastructure;

internal static class TaskSyncTables
{
    public static readonly SyncTableDefinition<TaskItem, TaskId> Tasks =
        new SyncTableDefinition<TaskItem, TaskId>("tasks", id => new TaskId(id), t => t.Id.Value, id => new TaskItem(id))
            .Field<TaskName, string?>(SyncFields.Name, t => t.Name, name => name.Value, TaskName.Create, (t, name) => t.Name = name)
            .Field<ProjectId?, Guid?>(SyncFields.ProjectId, t => t.ProjectId, id => id?.Value, ToProjectId, (t, id) => t.ProjectId = id)
            .Field<UserProfileId, Guid>(SyncFields.AssigneeId, t => t.AssigneeId, id => id.Value, id => new UserProfileId(id), (t, id) => t.AssigneeId = id)
            .Field<TaskDue?, string?>(SyncFields.Due, t => t.Due, due => due?.ToString(), TaskDue.Create, (t, due) => t.Due = due)
            .Field(SyncFields.Starred, t => t.Starred, (t, starred) => t.Starred = starred)
            .Field<TaskState, string?>(SyncFields.Status, t => t.Status, status => status.Value, TaskState.Create, (t, status) => t.Status = status)
            .ReadOnly(SyncFields.CreatedBy, t => t.CreatedBy.Value)
            .ReadOnly(SyncFields.CreatedAt, t => t.CreatedAt)
            .ReadOnly(SyncFields.ClosedAt, t => t.ClosedAt)
            .InProject(InProject);

    private static Result<ProjectId?> ToProjectId(Guid? id) =>
        Result<ProjectId?>.Success(id is { } value ? new ProjectId(value) : null);

    private static Expression<Func<TaskItem, bool>> InProject(Guid projectId)
    {
        var id = new ProjectId(projectId);

        return task => task.ProjectId == id;
    }
}
