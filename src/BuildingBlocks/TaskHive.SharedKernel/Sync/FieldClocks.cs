using System.Collections.Immutable;

namespace TaskHive.SharedKernel.Sync;

public sealed class FieldClocks : IEquatable<FieldClocks>
{
    public static readonly FieldClocks Empty = new(ImmutableSortedDictionary.Create<string, Hlc>(StringComparer.Ordinal));

    private readonly ImmutableSortedDictionary<string, Hlc> fields;

    private FieldClocks(ImmutableSortedDictionary<string, Hlc> fields) => this.fields = fields;

    public IReadOnlyDictionary<string, Hlc> Fields => fields;

    public static FieldClocks From(IEnumerable<KeyValuePair<string, Hlc>> fields) =>
        new(ImmutableSortedDictionary.CreateRange(StringComparer.Ordinal, fields));

    public Hlc? Of(string field) => fields.TryGetValue(field, out var stamp) ? stamp : null;

    public FieldClocks With(string field, Hlc stamp) => new(fields.SetItem(field, stamp));

    public bool Equals(FieldClocks? other) =>
        other is not null
        && fields.Count == other.fields.Count
        && fields.All(field => other.fields.TryGetValue(field.Key, out var stamp) && stamp == field.Value);

    public override bool Equals(object? obj) => Equals(obj as FieldClocks);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var (field, stamp) in fields)
        {
            hash.Add(field, StringComparer.Ordinal);
            hash.Add(stamp);
        }

        return hash.ToHashCode();
    }
}
