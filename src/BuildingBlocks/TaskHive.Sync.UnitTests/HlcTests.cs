using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync.UnitTests;

public class HlcTests
{
    [Fact]
    public void Formats_as_fixed_width_text_and_parses_back()
    {
        var stamp = new Hlc(1797238800000, 7, "phone-1");

        Assert.Equal("001797238800000:00007:phone-1", stamp.ToString());
        Assert.Equal(stamp, Hlc.Parse(stamp.ToString()));
    }

    [Fact]
    public void Clamps_to_the_current_millisecond_and_keeps_counter_and_node()
    {
        var now = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        var ahead = new Hlc(now.AddMinutes(10).ToUnixTimeMilliseconds(), 3, "phone");

        var clamped = ahead.Clamp(now, TimeSpan.FromMinutes(5));

        Assert.Equal(new Hlc(now.ToUnixTimeMilliseconds(), 3, "phone"), clamped);
    }
}
