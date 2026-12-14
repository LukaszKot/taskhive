using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync.UnitTests;

public class FieldClocksTests
{
    private static readonly Hlc Earlier = Hlc.Parse("001797238800000:00000:web");
    private static readonly Hlc Later = Hlc.Parse("001797239100000:00000:phone");

    [Fact]
    public void A_field_without_a_clock_has_none()
    {
        Assert.Null(FieldClocks.Empty.Of("title"));
    }

    [Fact]
    public void With_returns_new_clocks_and_leaves_the_original_unchanged()
    {
        var original = FieldClocks.Empty.With("title", Earlier);

        var changed = original.With("title", Later);

        Assert.Equal(Earlier, original.Of("title"));
        Assert.Equal(Later, changed.Of("title"));
    }

    [Fact]
    public void Clocks_with_the_same_fields_and_stamps_are_equal()
    {
        var first = FieldClocks.Empty.With("title", Earlier).With("due", Later);
        var second = FieldClocks.Empty.With("due", Later).With("title", Earlier);

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, first.With("title", Later));
    }
}
