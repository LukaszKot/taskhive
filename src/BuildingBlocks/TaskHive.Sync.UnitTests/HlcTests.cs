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

    [Fact]
    public void A_server_stamp_takes_the_servers_time_when_that_is_later()
    {
        var now = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        var expected = new Hlc(now.ToUnixTimeMilliseconds(), 0, "server");

        Assert.Equal(expected, Hlc.Server(now, null));
        Assert.Equal(expected, Hlc.Server(now, new Hlc(now.AddMinutes(-1).ToUnixTimeMilliseconds(), 7, "phone")));
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(5, 0)]
    [InlineData(5, 99999)]
    public void A_server_stamp_beats_a_stamp_at_or_ahead_of_the_servers_time(int minutesAhead, int counter)
    {
        var now = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        var after = new Hlc(now.AddMinutes(minutesAhead).ToUnixTimeMilliseconds(), counter, "web");

        var stamp = Hlc.Server(now, after);

        Assert.True(stamp > after);
        Assert.Equal(stamp, Hlc.Parse(stamp.ToString()));
    }
}
