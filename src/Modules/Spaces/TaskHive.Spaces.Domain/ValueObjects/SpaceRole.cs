using TaskHive.SharedKernel.Results;

namespace TaskHive.Spaces.Domain.ValueObjects;

public sealed record SpaceRole
{
    public const int MaxLength = 16;

    public static readonly SpaceRole Owner = new("Owner", 0);

    public static readonly SpaceRole Admin = new("Admin", 1);

    public static readonly SpaceRole Member = new("Member", 2);

    private static readonly SpaceRole[] Roles = [Owner, Admin, Member];

    private SpaceRole(string value, int rank)
    {
        Value = value;
        Rank = rank;
    }

    public string Value { get; }

    public int Rank { get; }

    public static Result<SpaceRole> Create(string? value)
    {
        var role = Roles.SingleOrDefault(r => r.Value == value);

        return role is null ? Error.Validation($"'{value}' is not a space role. Use Owner, Admin or Member.") : role;
    }

    public override string ToString() => Value;
}
