namespace TaskHive.Sync.UnitTests;

public class SyncCursorTests
{
    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(0x0000_0000_0000_07D1UL)]
    [InlineData(ulong.MaxValue)]
    public void Round_trips(ulong changeSeq)
    {
        var cursor = SyncCursor.Encode(changeSeq);

        Assert.True(SyncCursor.TryDecode(cursor, out var decoded));
        Assert.Equal(changeSeq, decoded);
        Assert.DoesNotContain(cursor, c => c is '+' or '/' or '=');
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void No_cursor_means_from_the_start(string? cursor)
    {
        Assert.True(SyncCursor.TryDecode(cursor, out var decoded));
        Assert.Equal(0UL, decoded);
    }

    [Theory]
    [InlineData("not a cursor")]
    [InlineData("AAAA")]
    [InlineData("AAAAAAAAAAAAAAAA")]
    public void Rejects_a_malformed_cursor(string cursor)
    {
        Assert.False(SyncCursor.TryDecode(cursor, out _));
    }
}
