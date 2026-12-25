using TaskHive.SharedKernel.Sync;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Work.Domain;
using TaskHive.Work.Domain.Aggregates;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.UnitTests;

public class TaskItemTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    private readonly UserProfileId _author = new(Guid.NewGuid());

    private readonly UserProfileId _other = new(Guid.NewGuid());

    private readonly TaskItem _task = new(new TaskId(Guid.NewGuid()));

    [Fact]
    public void Only_the_author_has_just_created_it_and_only_for_five_minutes()
    {
        _task.RecordCreation(_author, Now);

        Assert.Equal((_author, Now), (_task.CreatedBy, _task.CreatedAt));
        Assert.True(_task.WasJustCreatedBy(_author, Now.AddMinutes(5)));
        Assert.False(_task.WasJustCreatedBy(_author, Now.AddMinutes(5).AddMilliseconds(1)));
        Assert.False(_task.WasJustCreatedBy(_other, Now));
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("Abandoned")]
    public void Closing_takes_the_time_of_the_edit_and_restoring_clears_it(string status)
    {
        _task.Status = TaskState.Create(status).Value;
        _task.RecordStatusChange(new Hlc(Now.ToUnixTimeMilliseconds(), 0, "phone"));
        var closedAt = _task.ClosedAt;
        _task.Status = TaskState.Active;
        _task.RecordStatusChange(new Hlc(Now.AddHours(1).ToUnixTimeMilliseconds(), 0, "phone"));

        Assert.Equal(Now, closedAt);
        Assert.Null(_task.ClosedAt);
    }

    [Fact]
    public void Passing_it_on_beats_the_stored_stamp_even_when_that_is_ahead()
    {
        var ahead = new Hlc(Now.AddMinutes(3).ToUnixTimeMilliseconds(), 2, "phone");
        _task.AssigneeId = _author;
        _task.Stamp(SyncFields.AssigneeId, ahead);

        _task.PassTo(_other, Now);

        Assert.Equal(_other, _task.AssigneeId);
        Assert.True(_task.FieldClocks.Of(SyncFields.AssigneeId) > ahead);
    }
}
