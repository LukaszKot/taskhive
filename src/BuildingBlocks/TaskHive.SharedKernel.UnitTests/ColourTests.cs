using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.ValueObjects;

namespace TaskHive.SharedKernel.UnitTests;

public class ColourTests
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
        Assert.Equal(value, Colour.Create(value).Value.Value);
    }

    [Fact]
    public void A_palette_colour_equals_its_named_instance()
    {
        Assert.Equal(Colour.Teal, Colour.Create("Teal").Value);
    }

    [Fact]
    public void No_colour_means_blue()
    {
        Assert.Equal(Colour.Blue, Colour.Create(null).Value);
    }

    [Theory]
    [InlineData("Magenta")]
    [InlineData("teal")]
    [InlineData("3")]
    [InlineData("")]
    public void A_colour_outside_the_palette_is_invalid(string value)
    {
        Assert.Equal(ErrorType.Validation, Colour.Create(value).Error?.Type);
    }
}
