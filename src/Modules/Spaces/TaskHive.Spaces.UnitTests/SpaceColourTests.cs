using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceColourTests
{
    [Theory]
    [InlineData("Red")]
    [InlineData("Orange")]
    [InlineData("Yellow")]
    [InlineData("Green")]
    [InlineData("Teal")]
    [InlineData("Blue")]
    [InlineData("Purple")]
    [InlineData("Pink")]
    [InlineData("Grey")]
    public void A_palette_colour_is_valid(string value)
    {
        Assert.Equal(value, SpaceColour.Create(value).Value.Value);
    }

    [Fact]
    public void A_palette_colour_equals_its_named_instance()
    {
        Assert.Equal(SpaceColour.Teal, SpaceColour.Create("Teal").Value);
    }

    [Fact]
    public void No_colour_means_blue()
    {
        Assert.Equal(SpaceColour.Blue, SpaceColour.Create(null).Value);
    }

    [Theory]
    [InlineData("Magenta")]
    [InlineData("teal")]
    [InlineData("3")]
    [InlineData("")]
    public void A_colour_outside_the_palette_is_invalid(string value)
    {
        Assert.Equal(ErrorType.Validation, SpaceColour.Create(value).Error?.Type);
    }
}
