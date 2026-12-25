using System.Globalization;

using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record TaskDue
{
    private const string DateFormat = "yyyy-MM-dd";

    private const string DateTimeFormat = "yyyy-MM-dd'T'HH:mm";

    private TaskDue(DateOnly date, TimeOnly? time)
    {
        Date = date;
        Time = time;
    }

    public DateOnly Date { get; private init; }

    public TimeOnly? Time { get; private init; }

    public static Result<TaskDue?> Create(string? value)
    {
        if (value is null)
        {
            return Result<TaskDue?>.Success(null);
        }

        if (DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return new TaskDue(date, null);
        }

        return DateTime.TryParseExact(value, DateTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var moment)
            && moment.ToString(DateTimeFormat, CultureInfo.InvariantCulture) == value
            ? new TaskDue(DateOnly.FromDateTime(moment), TimeOnly.FromDateTime(moment))
            : Error.Validation("A due date must look like 2026-12-28 or 2026-12-28T14:30.");
    }

    public override string ToString() => Time is { } time
        ? Date.ToDateTime(time).ToString(DateTimeFormat, CultureInfo.InvariantCulture)
        : Date.ToString(DateFormat, CultureInfo.InvariantCulture);
}
