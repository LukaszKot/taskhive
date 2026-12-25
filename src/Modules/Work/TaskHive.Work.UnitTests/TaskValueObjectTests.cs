using TaskHive.SharedKernel.Results;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.UnitTests;

public class TaskValueObjectTests
{
    [Fact]
    public void A_name_is_trimmed_and_has_1_to_255_characters()
    {
        Assert.Equal("Call bank", TaskName.Create("  Call bank ").Value.Value);
        Assert.True(TaskName.Create(new string('a', 255)).IsSuccess);
        Assert.Equal(ErrorType.Validation, TaskName.Create(new string('a', 256)).Error?.Type);
        Assert.Equal(ErrorType.Validation, TaskName.Create("  ").Error?.Type);
        Assert.Equal(ErrorType.Validation, TaskName.Create(null).Error?.Type);
    }

    [Theory]
    [InlineData("Active", true)]
    [InlineData("Completed", true)]
    [InlineData("Abandoned", true)]
    [InlineData("completed", false)]
    [InlineData(null, false)]
    public void State_values(string? value, bool valid) => Assert.Equal(valid, TaskState.Create(value).IsSuccess);

    [Fact]
    public void A_due_date_has_an_optional_time()
    {
        var day = TaskDue.Create("2026-12-28").Value;
        var moment = TaskDue.Create("2026-12-28T14:30").Value;

        Assert.Equal((new DateOnly(2026, 12, 28), null), (day!.Date, day.Time));
        Assert.Equal((new DateOnly(2026, 12, 28), new TimeOnly(14, 30)), (moment!.Date, moment.Time!.Value));
        Assert.Equal("2026-12-28", day.ToString());
        Assert.Equal("2026-12-28T14:30", moment.ToString());
        Assert.True(TaskDue.Create(null).IsSuccess);
        Assert.Null(TaskDue.Create(null).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("14:30")]
    [InlineData("28.12.2026")]
    [InlineData("2026-02-30")]
    [InlineData("2026-12-28T24:00")]
    [InlineData("2026-12-28T14:30:15")]
    [InlineData("2026-12-28T14:30Z")]
    public void A_malformed_due_date_is_refused(string value) =>
        Assert.Equal(
            "A due date must look like 2026-12-28 or 2026-12-28T14:30.",
            TaskDue.Create(value).Error?.Description);
}
