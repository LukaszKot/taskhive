using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_personal_space_is_named_Personal()
    {
        var space = Space.CreatePersonal(UserProfile.Create("oid", "Ada", "ada@example.test", Now), Now);

        Assert.Equal("Personal", space.Name);
        Assert.Equal(Now, space.CreatedAt);
    }

    [Fact]
    public void A_personal_space_has_its_creator_as_the_only_member_and_owner()
    {
        var owner = UserProfile.Create("oid", "Ada", "ada@example.test", Now);

        var space = Space.CreatePersonal(owner, Now);

        var membership = Assert.Single(space.Memberships);
        Assert.Equal(space.Id, membership.SpaceId);
        Assert.Equal(owner.Id, membership.UserProfileId);
        Assert.Equal(SpaceRole.Owner, membership.Role);
    }
}
