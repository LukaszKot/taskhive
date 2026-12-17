using TaskHive.SharedKernel.Results;
using TaskHive.Spaces.Domain.ValueObjects;

namespace TaskHive.Spaces.UnitTests;

public class SpaceEmojiTests
{
    [Theory]
    [InlineData("🐝")]
    [InlineData("👩🏽‍💻")]
    [InlineData("🇵🇱")]
    [InlineData("❤️")]
    public void An_emoji_is_one_symbol(string value)
    {
        Assert.Equal(value, SpaceEmoji.Create(value).Value.Value);
    }

    [Fact]
    public void An_emoji_is_trimmed()
    {
        Assert.Equal("🐝", SpaceEmoji.Create(" 🐝 ").Value.Value);
    }

    [Theory]
    [InlineData("🐝🐝")]
    [InlineData("A")]
    [InlineData("7")]
    [InlineData("ab")]
    [InlineData(" ")]
    public void Text_blank_or_several_symbols_are_invalid(string value)
    {
        Assert.Equal(ErrorType.Validation, SpaceEmoji.Create(value).Error?.Type);
    }
}
