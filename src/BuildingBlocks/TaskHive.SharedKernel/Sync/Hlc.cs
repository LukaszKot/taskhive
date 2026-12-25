using System.Globalization;
using System.Text.RegularExpressions;

namespace TaskHive.SharedKernel.Sync;

public readonly partial record struct Hlc(long Milliseconds, int Counter, string Node) : IComparable<Hlc>
{
    public const string ServerNode = "server";

    private const int MaxCounter = 99999;

    public DateTimeOffset Time => DateTimeOffset.FromUnixTimeMilliseconds(Milliseconds);

    public static bool operator <(Hlc left, Hlc right) => left.CompareTo(right) < 0;

    public static bool operator >(Hlc left, Hlc right) => left.CompareTo(right) > 0;

    public static bool operator <=(Hlc left, Hlc right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Hlc left, Hlc right) => left.CompareTo(right) >= 0;

    public static bool TryParse(string? value, out Hlc stamp)
    {
        var match = value is null ? Match.Empty : Format().Match(value);
        if (!match.Success)
        {
            stamp = default;
            return false;
        }

        stamp = new Hlc(
            long.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture),
            int.Parse(match.Groups[2].ValueSpan, CultureInfo.InvariantCulture),
            match.Groups[3].Value);
        return true;
    }

    public static Hlc Parse(string value) =>
        TryParse(value, out var stamp) ? stamp : throw new FormatException($"'{value}' is not an HLC stamp.");

    public static Hlc Server(DateTimeOffset now, Hlc? after)
    {
        var milliseconds = now.ToUnixTimeMilliseconds();
        if (after is not { } previous || previous.Milliseconds < milliseconds)
        {
            return new Hlc(milliseconds, 0, ServerNode);
        }

        return previous.Counter < MaxCounter
            ? new Hlc(previous.Milliseconds, previous.Counter + 1, ServerNode)
            : new Hlc(previous.Milliseconds + 1, 0, ServerNode);
    }

    public Hlc Clamp(DateTimeOffset now, TimeSpan maxSkew) =>
        Milliseconds > (now + maxSkew).ToUnixTimeMilliseconds()
            ? this with { Milliseconds = now.ToUnixTimeMilliseconds() }
            : this;

    public int CompareTo(Hlc other)
    {
        var byMilliseconds = Milliseconds.CompareTo(other.Milliseconds);
        if (byMilliseconds != 0)
        {
            return byMilliseconds;
        }

        var byCounter = Counter.CompareTo(other.Counter);

        return byCounter != 0 ? byCounter : string.CompareOrdinal(Node, other.Node);
    }

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Milliseconds:D15}:{Counter:D5}:{Node}");

    [GeneratedRegex(@"\A([0-9]{15}):([0-9]{5}):([A-Za-z0-9-]{1,64})\z")]
    private static partial Regex Format();
}
