using TaskHive.SharedKernel.Results;
using TaskHive.Work.Domain.ValueObjects;

namespace TaskHive.Work.UnitTests;

public class ProjectValueObjectTests
{
    [Fact]
    public void A_name_is_trimmed_and_has_1_to_100_characters()
    {
        Assert.Equal("Garden", ProjectName.Create("  Garden ").Value.Value);
        Assert.True(ProjectName.Create(new string('a', 100)).IsSuccess);
        Assert.Equal(ErrorType.Validation, ProjectName.Create(new string('a', 101)).Error?.Type);
        Assert.Equal(ErrorType.Validation, ProjectName.Create("  ").Error?.Type);
        Assert.Equal(ErrorType.Validation, ProjectName.Create(null).Error?.Type);
    }

    [Fact]
    public void A_purpose_is_optional_and_has_at_most_2000_characters()
    {
        Assert.Null(ProjectPurpose.Create(null).Value);
        Assert.Null(ProjectPurpose.Create(" ").Value);
        Assert.Equal("Grow food", ProjectPurpose.Create(" Grow food ").Value?.Value);
        Assert.True(ProjectPurpose.Create(new string('a', 2000)).IsSuccess);
        Assert.Equal(ErrorType.Validation, ProjectPurpose.Create(new string('a', 2001)).Error?.Type);
    }

    [Theory]
    [InlineData("Open", true)]
    [InlineData("Limited", true)]
    [InlineData("Private", true)]
    [InlineData("open", false)]
    [InlineData(null, false)]
    public void Access_values(string? value, bool valid) => Assert.Equal(valid, ProjectAccess.Create(value).IsSuccess);

    [Theory]
    [InlineData("Active", true)]
    [InlineData("Ended", true)]
    [InlineData("ended", false)]
    [InlineData(null, false)]
    public void State_values(string? value, bool valid) => Assert.Equal(valid, ProjectState.Create(value).IsSuccess);

    [Theory]
    [InlineData("Manager", true)]
    [InlineData("Member", true)]
    [InlineData("Guest", true)]
    [InlineData("Owner", false)]
    [InlineData(null, false)]
    public void Role_values(string? value, bool valid) => Assert.Equal(valid, ProjectRole.Create(value).IsSuccess);
}
