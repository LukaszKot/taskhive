using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceRoleTests
{
    [Theory]
    [InlineData("Owner")]
    [InlineData("Admin")]
    [InlineData("Member")]
    public void A_space_role_is_valid(string value)
    {
        Assert.Equal(value, SpaceRole.Create(value).Value.Value);
    }

    [Fact]
    public void A_space_role_equals_its_named_instance()
    {
        Assert.Equal(SpaceRole.Admin, SpaceRole.Create("Admin").Value);
    }

    [Theory]
    [InlineData("Boss")]
    [InlineData("admin")]
    [InlineData("1")]
    [InlineData("")]
    [InlineData(null)]
    public void Anything_else_is_not_a_space_role(string? value)
    {
        Assert.Equal(ErrorType.Validation, SpaceRole.Create(value).Error?.Type);
    }
}
