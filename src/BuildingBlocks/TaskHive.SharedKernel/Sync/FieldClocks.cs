namespace TaskHive.SharedKernel.Sync;

public sealed class FieldClocks : IEquatable<FieldClocks>
{
    public static readonly FieldClocks Empty = new();

    public IReadOnlyDictionary<string, Hlc> Fields => throw new NotImplementedException();

    public static FieldClocks From(IEnumerable<KeyValuePair<string, Hlc>> fields) => throw new NotImplementedException();

    public Hlc? Of(string field) => throw new NotImplementedException();

    public FieldClocks With(string field, Hlc stamp) => throw new NotImplementedException();

    public bool Equals(FieldClocks? other) => throw new NotImplementedException();

    public override bool Equals(object? obj) => Equals(obj as FieldClocks);

    public override int GetHashCode() => throw new NotImplementedException();
}
