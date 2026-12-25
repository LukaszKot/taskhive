using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class TaskItem(TaskId id) : SyncedEntity
{
    public static readonly Error NotFound = Error.NotFound("The task was not found.");

    public TaskId Id { get; private set; } = id;

    public TaskName Name { get; set; } = null!;

    public ProjectId? ProjectId { get; set; }

    public UserProfileId AssigneeId { get; set; }

    public TaskDue? Due { get; set; }

    public bool Starred { get; set; }

    public TaskState Status { get; set; } = TaskState.Active;

    public UserProfileId CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public void RecordCreation(UserProfileId author, DateTimeOffset now)
    {
    }

    public bool WasJustCreatedBy(UserProfileId person, DateTimeOffset now) => false;

    public void RecordStatusChange(Hlc stamp)
    {
    }

    public void PassTo(UserProfileId person, DateTimeOffset at)
    {
    }
}
