using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain.Entities;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.Domain.Aggregates;

public sealed class TaskItem(TaskId id) : SyncedEntity
{
    public static readonly Error NotFound = Error.NotFound("The task was not found.");

    private static readonly TimeSpan AuthorDeleteWindow = TimeSpan.FromMinutes(5);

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
        CreatedBy = author;
        CreatedAt = now;
    }

    public bool WasJustCreatedBy(UserProfileId person, DateTimeOffset now) =>
        person == CreatedBy && now - CreatedAt <= AuthorDeleteWindow;

    public void RecordStatusChange(Hlc stamp) =>
        ClosedAt = Status == TaskState.Active ? null : stamp.Time;

    public void PassTo(UserProfileId person, DateTimeOffset at)
    {
        AssigneeId = person;
        Stamp(SyncFields.AssigneeId, Hlc.Server(at, FieldClocks.Of(SyncFields.AssigneeId)));
    }
}
