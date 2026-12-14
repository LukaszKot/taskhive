namespace TaskHive.SharedKernel.Sync;

public readonly record struct Hlc(long Milliseconds, int Counter, string Node) : IComparable<Hlc>
{
    public static bool operator <(Hlc left, Hlc right) => left.CompareTo(right) < 0;

    public static bool operator >(Hlc left, Hlc right) => left.CompareTo(right) > 0;

    public static bool operator <=(Hlc left, Hlc right) => left.CompareTo(right) <= 0;

    public static bool operator >=(Hlc left, Hlc right) => left.CompareTo(right) >= 0;

    public static bool TryParse(string? value, out Hlc stamp) => throw new NotImplementedException();

    public static Hlc Parse(string value) => throw new NotImplementedException();

    public Hlc Clamp(DateTimeOffset now, TimeSpan maxSkew) => throw new NotImplementedException();

    public int CompareTo(Hlc other) => throw new NotImplementedException();

    public override string ToString() => throw new NotImplementedException();
}
