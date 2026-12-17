using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceNameTests
{
    [Fact]
    public void A_name_is_trimmed()
    {
        Assert.Equal("Work", SpaceName.Create("  Work  ").Value.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_name_is_invalid(string value)
    {
        Assert.Equal(ErrorType.Validation, SpaceName.Create(value).Error?.Type);
    }

    [Fact]
    public void A_name_is_at_most_100_characters()
    {
        Assert.True(SpaceName.Create(new string('a', 100)).IsSuccess);
        Assert.Equal(ErrorType.Validation, SpaceName.Create(new string('a', 101)).Error?.Type);
    }

    [Fact]
    public void Names_with_the_same_text_are_equal()
    {
        Assert.Equal(SpaceName.Create("Work").Value, SpaceName.Create(" Work ").Value);
    }
}
