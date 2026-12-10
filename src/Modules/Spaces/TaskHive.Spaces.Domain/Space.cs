namespace TaskHive.Spaces.Domain;

public sealed class Space
{
    public const string PersonalName = "Personal";

    private readonly List<SpaceMembership> memberships = [];

    private Space()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyCollection<SpaceMembership> Memberships => memberships;

    public static Space CreatePersonal(UserProfile owner, DateTimeOffset now)
    {
        var space = new Space { Id = Guid.CreateVersion7(now), Name = PersonalName, CreatedAt = now };
        space.memberships.Add(new SpaceMembership(space.Id, owner.Id, SpaceRole.Owner));

        return space;
    }
}
