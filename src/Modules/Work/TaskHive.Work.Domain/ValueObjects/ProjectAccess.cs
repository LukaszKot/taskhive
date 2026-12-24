using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record ProjectAccess
{
    public const int MaxLength = 16;

    public static readonly ProjectAccess Open = new("Open");

    public static readonly ProjectAccess Limited = new("Limited");

    public static readonly ProjectAccess Private = new("Private");

    private static readonly ProjectAccess[] All = [Open, Limited, Private];

    private ProjectAccess(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ProjectAccess> Create(string? value)
    {
        var match = All.SingleOrDefault(candidate => candidate.Value == value);

        return match is null ? Error.Validation($"'{value}' is not a project access. Use Open, Limited or Private.") : match;
    }

    public override string ToString() => Value;
}
