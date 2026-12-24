using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.Events;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static readonly UserProfile Owner = UserProfile.Create("oid", "Ada", "ada@example.test", Now);

    private static readonly UserProfileId Actor = new(Guid.CreateVersion7(Now.AddSeconds(1)));

    private static readonly UserProfileId Target = new(Guid.CreateVersion7(Now.AddSeconds(2)));

    private static readonly UserProfileId Stranger = new(Guid.CreateVersion7(Now.AddSeconds(3)));

    [Fact]
    public void A_personal_space_is_named_Personal()
    {
        var space = Space.CreatePersonal(Owner, Now);

        Assert.Equal("Personal", space.Name.Value);
        Assert.Equal(Now, space.CreatedAt);
    }

    [Fact]
    public void A_personal_space_has_its_creator_as_the_only_member_and_owner()
    {
        var space = Space.CreatePersonal(Owner, Now);

        var membership = Assert.Single(space.Memberships);
        Assert.Equal(space.Id, membership.SpaceId);
        Assert.Equal(Owner.Id, membership.UserProfileId);
        Assert.Equal(SpaceRole.Owner, membership.Role);
    }

    [Fact]
    public void A_personal_space_is_blue_without_an_emoji()
    {
        var space = Space.CreatePersonal(Owner, Now);

        Assert.Null(space.Emoji);
        Assert.Equal(Colour.Blue, space.Colour);
    }

    [Fact]
    public void A_new_space_has_its_settings_and_its_creator_as_owner()
    {
        var space = Space.Create("  Work  ", "🐝", "Teal", Owner, Now).Value;

        Assert.Equal("Work", space.Name.Value);
        Assert.Equal("🐝", space.Emoji?.Value);
        Assert.Equal(Colour.Teal, space.Colour);
        Assert.Equal(Now, space.CreatedAt);
        var membership = Assert.Single(space.Memberships);
        Assert.Equal(Owner.Id, membership.UserProfileId);
        Assert.Equal(SpaceRole.Owner, membership.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_blank_emoji_means_none(string emoji)
    {
        Assert.Null(Space.Create("Work", emoji, "Blue", Owner, Now).Value.Emoji);
    }

    [Fact]
    public void Changing_settings_replaces_name_emoji_and_colour()
    {
        var space = Space.Create("Work", "🐝", "Teal", Owner, Now).Value;

        var result = space.ChangeSettings("Home", null, "Pink");

        Assert.True(result.IsSuccess);
        Assert.Equal("Home", space.Name.Value);
        Assert.Null(space.Emoji);
        Assert.Equal(Colour.Pink, space.Colour);
    }

    [Fact]
    public void Invalid_settings_change_nothing()
    {
        var space = Space.Create("Work", "🐝", "Teal", Owner, Now).Value;

        var result = space.ChangeSettings("Home", "not an emoji", "Pink");

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
        Assert.Equal("Work", space.Name.Value);
        Assert.Equal("🐝", space.Emoji?.Value);
        Assert.Equal(Colour.Teal, space.Colour);
    }

    [Fact]
    public void A_space_without_a_colour_is_blue()
    {
        Assert.Equal(Colour.Blue, Space.Create("Work", null, null, Owner, Now).Value.Colour);
    }

    [Fact]
    public void Every_invalid_setting_is_reported_at_once()
    {
        var result = Space.Create(" ", "AB", "Magenta", Owner, Now);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
        Assert.Contains("space name", result.Error!.Description, StringComparison.Ordinal);
        Assert.Contains("single emoji", result.Error.Description, StringComparison.Ordinal);
        Assert.Contains("Magenta", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void The_owner_as_the_only_member_can_leave()
    {
        var space = Space.CreatePersonal(Owner, Now);

        var result = space.Leave(Owner.Id);

        Assert.True(result.IsSuccess);
        Assert.Empty(space.Memberships);
    }

    [Fact]
    public void Someone_who_is_not_a_member_cannot_leave()
    {
        var space = Space.CreatePersonal(Owner, Now);
        var stranger = UserProfile.Create("other", null, null, Now);

        var result = space.Leave(stranger.Id);

        Assert.Equal(ErrorType.NotFound, result.Error?.Type);
        Assert.Single(space.Memberships);
    }

    [Fact]
    public void A_new_membership_records_when_the_owner_joined()
    {
        var space = Space.CreatePersonal(Owner, Now);

        Assert.Equal(Now, Assert.Single(space.Memberships).JoinedAt);
    }

    [Theory]
    [InlineData("Owner", "Member", "Admin")]
    [InlineData("Owner", "Admin", "Member")]
    [InlineData("Admin", "Member", "Admin")]
    [InlineData("Admin", "Admin", "Member")]
    public void The_owner_and_admins_promote_and_demote(string actorRole, string from, string to)
    {
        var space = SpaceWith(Role(actorRole), Role(from));

        var result = space.ChangeRole(ActorFor(Role(actorRole)), Target, Role(to));

        Assert.True(result.IsSuccess);
        Assert.Equal(Role(to), RoleOf(space, Target));
    }

    [Theory]
    [InlineData("Member", "Admin")]
    [InlineData("Admin", "Member")]
    public void A_member_cannot_change_roles(string from, string to)
    {
        var space = SpaceWith(SpaceRole.Member, Role(from));

        var result = space.ChangeRole(Actor, Target, Role(to));

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(Role(from), RoleOf(space, Target));
    }

    [Fact]
    public void An_admin_cannot_change_the_owners_role()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.ChangeRole(Actor, Owner.Id, SpaceRole.Member);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Fact]
    public void The_owner_cannot_demote_themselves()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.ChangeRole(Owner.Id, Owner.Id, SpaceRole.Admin);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Member")]
    public void The_owner_hands_over_ownership_and_becomes_an_admin(string targetRole)
    {
        var space = SpaceWith(SpaceRole.Admin, Role(targetRole));

        var result = space.ChangeRole(Owner.Id, Target, SpaceRole.Owner);

        Assert.True(result.IsSuccess);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Target));
        Assert.Equal(SpaceRole.Admin, RoleOf(space, Owner.Id));
        Assert.Single(space.Memberships, m => m.Role == SpaceRole.Owner);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Member")]
    public void Only_the_owner_hands_over_ownership(string actorRole)
    {
        var space = SpaceWith(Role(actorRole), SpaceRole.Member);

        var result = space.ChangeRole(Actor, Target, SpaceRole.Owner);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
        Assert.Equal(SpaceRole.Member, RoleOf(space, Target));
    }

    [Fact]
    public void Giving_someone_the_role_they_have_changes_nothing()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Admin);
        var version = space.MembershipVersion;

        var result = space.ChangeRole(Actor, Target, SpaceRole.Admin);

        Assert.True(result.IsSuccess);
        Assert.Equal(SpaceRole.Admin, RoleOf(space, Target));
        Assert.Equal(version, space.MembershipVersion);
    }

    [Fact]
    public void Changing_the_role_of_someone_who_is_not_a_member_is_not_found()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.ChangeRole(Actor, Stranger, SpaceRole.Admin);

        Assert.Equal(ErrorType.NotFound, result.Error?.Type);
    }

    [Theory]
    [InlineData("Owner", "Admin")]
    [InlineData("Owner", "Member")]
    [InlineData("Admin", "Admin")]
    [InlineData("Admin", "Member")]
    public void The_owner_and_admins_remove_admins_and_members(string actorRole, string targetRole)
    {
        var space = SpaceWith(Role(actorRole), Role(targetRole));

        var result = space.RemoveMember(ActorFor(Role(actorRole)), Target);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(space.Memberships, m => m.UserProfileId == Target);
    }

    [Fact]
    public void A_member_cannot_remove_anyone()
    {
        var space = SpaceWith(SpaceRole.Member, SpaceRole.Member);

        var result = space.RemoveMember(Actor, Target);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Contains(space.Memberships, m => m.UserProfileId == Target);
    }

    [Fact]
    public void An_admin_cannot_remove_the_owner()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.RemoveMember(Actor, Owner.Id);

        Assert.Equal(ErrorType.Forbidden, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Fact]
    public void Removing_someone_who_is_not_a_member_is_not_found()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.RemoveMember(Actor, Stranger);

        Assert.Equal(ErrorType.NotFound, result.Error?.Type);
    }

    [Theory]
    [InlineData("Owner")]
    [InlineData("Admin")]
    [InlineData("Member")]
    public void Removing_yourself_is_refused(string role)
    {
        var space = SpaceWith(Role(role), SpaceRole.Member);
        var actor = ActorFor(Role(role));
        var version = space.MembershipVersion;

        var result = space.RemoveMember(actor, actor);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
        Assert.Contains(space.Memberships, m => m.UserProfileId == actor);
        Assert.Equal(version, space.MembershipVersion);
    }

    [Theory]
    [InlineData("Admin")]
    [InlineData("Member")]
    public void An_admin_or_member_leaving_keeps_the_owner(string role)
    {
        var space = SpaceWith(Role(role), SpaceRole.Member);

        var result = space.Leave(Actor);

        Assert.True(result.IsSuccess);
        Assert.DoesNotContain(space.Memberships, m => m.UserProfileId == Actor);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Fact]
    public void The_owner_leaving_makes_the_earliest_joined_admin_owner()
    {
        var space = Space.CreatePersonal(Owner, Now);
        space.AddMember(Actor, SpaceRole.Member, Now.AddDays(1));
        space.AddMember(Target, SpaceRole.Admin, Now.AddDays(3));
        space.AddMember(Stranger, SpaceRole.Admin, Now.AddDays(2));

        var result = space.Leave(Owner.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Stranger));
        Assert.Equal(SpaceRole.Admin, RoleOf(space, Target));
        Assert.Equal(SpaceRole.Member, RoleOf(space, Actor));
    }

    [Fact]
    public void The_owner_leaving_without_admins_makes_the_earliest_joined_member_owner()
    {
        var space = Space.CreatePersonal(Owner, Now);
        space.AddMember(Actor, SpaceRole.Member, Now.AddDays(2));
        space.AddMember(Target, SpaceRole.Member, Now.AddDays(1));

        var result = space.Leave(Owner.Id);

        Assert.True(result.IsSuccess);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Target));
        Assert.Equal(SpaceRole.Member, RoleOf(space, Actor));
    }

    [Fact]
    public void The_owner_leaving_hands_over_to_the_member_they_name()
    {
        var space = Space.CreatePersonal(Owner, Now);
        space.AddMember(Actor, SpaceRole.Admin, Now.AddDays(1));
        space.AddMember(Target, SpaceRole.Member, Now.AddDays(2));

        var result = space.Leave(Owner.Id, Target);

        Assert.True(result.IsSuccess);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Target));
        Assert.Equal(SpaceRole.Admin, RoleOf(space, Actor));
        Assert.DoesNotContain(space.Memberships, m => m.UserProfileId == Owner.Id);
    }

    [Fact]
    public void The_owner_cannot_name_a_successor_who_is_not_a_member()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.Leave(Owner.Id, Stranger);

        Assert.Equal(ErrorType.NotFound, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Fact]
    public void The_owner_cannot_name_themselves_as_successor()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        var result = space.Leave(Owner.Id, Owner.Id);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
        Assert.Equal(SpaceRole.Owner, RoleOf(space, Owner.Id));
    }

    [Fact]
    public void Leaving_raises_an_event()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        space.Leave(Actor);

        Assert.Equal([new MemberLeft(space.Id, Actor)], space.DomainEvents);
    }

    [Fact]
    public void Removing_a_member_raises_an_event_about_the_removed_member()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);

        space.RemoveMember(Actor, Target);

        Assert.Equal([new MemberRemoved(space.Id, Target)], space.DomainEvents);
    }

    [Fact]
    public void A_refused_departure_raises_nothing()
    {
        var space = SpaceWith(SpaceRole.Member, SpaceRole.Admin);

        space.RemoveMember(Actor, Target);
        space.Leave(Stranger);
        space.Leave(Owner.Id, Stranger);

        Assert.Empty(space.DomainEvents);
    }

    [Fact]
    public void Every_membership_change_moves_the_membership_version()
    {
        var space = SpaceWith(SpaceRole.Admin, SpaceRole.Member);
        var versions = new List<int> { space.MembershipVersion };

        space.ChangeRole(Owner.Id, Target, SpaceRole.Admin);
        versions.Add(space.MembershipVersion);
        space.ChangeRole(Owner.Id, Target, SpaceRole.Owner);
        versions.Add(space.MembershipVersion);
        space.RemoveMember(Target, Actor);
        versions.Add(space.MembershipVersion);
        space.Leave(Target);
        versions.Add(space.MembershipVersion);

        Assert.Equal(versions.Count, versions.Distinct().Count());
    }

    [Fact]
    public void A_refused_change_keeps_the_membership_version()
    {
        var space = SpaceWith(SpaceRole.Member, SpaceRole.Admin);
        var version = space.MembershipVersion;

        space.ChangeRole(Actor, Target, SpaceRole.Member);
        space.RemoveMember(Actor, Target);

        Assert.Equal(version, space.MembershipVersion);
    }

    private static Space SpaceWith(SpaceRole actorRole, SpaceRole targetRole)
    {
        var space = Space.CreatePersonal(Owner, Now);
        if (actorRole != SpaceRole.Owner)
        {
            space.AddMember(Actor, actorRole, Now.AddDays(1));
        }

        space.AddMember(Target, targetRole, Now.AddDays(2));

        return space;
    }

    private static UserProfileId ActorFor(SpaceRole actorRole) => actorRole == SpaceRole.Owner ? Owner.Id : Actor;

    private static SpaceRole Role(string value) => SpaceRole.Create(value).Value;

    private static SpaceRole RoleOf(Space space, UserProfileId member) =>
        space.Memberships.Single(m => m.UserProfileId == member).Role;
}
