using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record ProjectState
{
    public const int MaxLength = 16;

    public static readonly ProjectState Active = new("Active");

    public static readonly ProjectState Ended = new("Ended");

    private static readonly ProjectState[] All = [Active, Ended];

    private ProjectState(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ProjectState> Create(string? value)
    {
        var match = All.SingleOrDefault(candidate => candidate.Value == value);

        return match is null ? Error.Validation($"'{value}' is not a project state. Use Active or Ended.") : match;
    }

    public override string ToString() => Value;
}
