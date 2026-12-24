using TaskHive.SharedKernel.Results;

namespace TaskHive.Work.Domain.ValueObjects;

public sealed record ProjectRole
{
    public const int MaxLength = 16;

    public static readonly ProjectRole Manager = new("Manager");

    public static readonly ProjectRole Member = new("Member");

    public static readonly ProjectRole Guest = new("Guest");

    private static readonly ProjectRole[] All = [Manager, Member, Guest];

    private ProjectRole(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<ProjectRole> Create(string? value)
    {
        var match = All.SingleOrDefault(candidate => candidate.Value == value);

        return match is null ? Error.Validation($"'{value}' is not a project role. Use Manager, Member or Guest.") : match;
    }

    public override string ToString() => Value;
}
