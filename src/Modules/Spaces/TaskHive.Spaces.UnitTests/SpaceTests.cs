using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.Aggregates;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static readonly UserProfile Owner = UserProfile.Create("oid", "Ada", "ada@example.test", Now);

    [Fact]
    public void A_personal_space_is_named_Personal()
    {
        var space = Space.CreatePersonal(Owner, Now);

        Assert.Equal("Personal", space.Name);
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
        Assert.Equal(SpaceColour.Blue, space.Colour);
    }

    [Fact]
    public void A_new_space_has_its_settings_and_its_creator_as_owner()
    {
        var space = Space.Create("  Work  ", "🐝", "Teal", Owner, Now).Value;

        Assert.Equal("Work", space.Name);
        Assert.Equal("🐝", space.Emoji);
        Assert.Equal(SpaceColour.Teal, space.Colour);
        Assert.Equal(Now, space.CreatedAt);
        var membership = Assert.Single(space.Memberships);
        Assert.Equal(Owner.Id, membership.UserProfileId);
        Assert.Equal(SpaceRole.Owner, membership.Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_invalid(string name)
    {
        var result = Space.Create(name, null, "Blue", Owner, Now);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
    }

    [Fact]
    public void A_name_longer_than_100_characters_is_invalid()
    {
        Assert.True(Space.Create(new string('a', 100), null, "Blue", Owner, Now).IsSuccess);
        Assert.Equal(ErrorType.Validation, Space.Create(new string('a', 101), null, "Blue", Owner, Now).Error?.Type);
    }

    [Theory]
    [InlineData("🐝")]
    [InlineData("👩🏽‍💻")]
    [InlineData("🇵🇱")]
    [InlineData("❤️")]
    public void An_emoji_is_one_symbol(string emoji)
    {
        Assert.True(Space.Create("Work", emoji, "Blue", Owner, Now).IsSuccess);
    }

    [Theory]
    [InlineData("🐝🐝")]
    [InlineData("A")]
    [InlineData("7")]
    [InlineData("ab")]
    public void An_emoji_that_is_text_or_several_symbols_is_invalid(string emoji)
    {
        var result = Space.Create("Work", emoji, "Blue", Owner, Now);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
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
        Assert.Equal("Home", space.Name);
        Assert.Null(space.Emoji);
        Assert.Equal(SpaceColour.Pink, space.Colour);
    }

    [Fact]
    public void Invalid_settings_change_nothing()
    {
        var space = Space.Create("Work", "🐝", "Teal", Owner, Now).Value;

        var result = space.ChangeSettings("Home", "not an emoji", "Pink");

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
        Assert.Equal("Work", space.Name);
        Assert.Equal("🐝", space.Emoji);
        Assert.Equal(SpaceColour.Teal, space.Colour);
    }

    [Theory]
    [InlineData("Magenta")]
    [InlineData("teal")]
    [InlineData("3")]
    public void An_unknown_colour_is_invalid(string colour)
    {
        var result = Space.Create("Work", null, colour, Owner, Now);

        Assert.Equal(ErrorType.Validation, result.Error?.Type);
    }

    [Fact]
    public void A_space_without_a_colour_is_blue()
    {
        Assert.Equal(SpaceColour.Blue, Space.Create("Work", null, null, Owner, Now).Value.Colour);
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
}
