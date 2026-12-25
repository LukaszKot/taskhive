using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record TaskDue
{
    private TaskDue(DateOnly date, TimeOnly? time)
    {
        Date = date;
        Time = time;
    }

    public DateOnly Date { get; private init; }

    public TimeOnly? Time { get; private init; }

    public static Result<TaskDue?> Create(string? value) => Error.Validation("Not implemented.");
}
