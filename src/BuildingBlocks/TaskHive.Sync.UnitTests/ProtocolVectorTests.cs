using System.Text.Json;
using System.Text.Json.Nodes;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync.UnitTests;

public class ProtocolVectorTests
{
    private static readonly JsonNode Vectors =
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "test-vectors.json")))!;

    public static TheoryData<string> Orderings => NamesOf("ordering");

    public static TheoryData<string> InvalidStamps => new(Vectors["invalidStamps"]!.AsArray().Select(stamp => stamp!.GetValue<string>()));

    public static TheoryData<string> Clampings => NamesOf("clamping");

    public static TheoryData<string> Merges => NamesOf("merges");

    [Theory]
    [MemberData(nameof(Orderings))]
    public void Stamps_order_the_same_way_parsed_and_as_text(string name)
    {
        var vector = Case("ordering", name);
        var earlier = vector["earlier"]!.GetValue<string>();
        var later = vector["later"]!.GetValue<string>();

        Assert.True(Hlc.Parse(earlier) < Hlc.Parse(later));
        Assert.True(string.CompareOrdinal(earlier, later) < 0);
    }

    [Theory]
    [MemberData(nameof(InvalidStamps))]
    public void Malformed_stamps_are_rejected(string stamp)
    {
        Assert.False(Hlc.TryParse(stamp, out _));
    }

    [Theory]
    [MemberData(nameof(Clampings))]
    public void Stamps_ahead_of_the_server_are_clamped(string name)
    {
        var vector = Case("clamping", name);

        var clamped = Hlc.Parse(vector["stamp"]!.GetValue<string>()).Clamp(NowOf(vector), MaxSkewOf(vector));

        Assert.Equal(vector["expected"]!.GetValue<string>(), clamped.ToString());
    }

    [Theory]
    [MemberData(nameof(Merges))]
    public void Merges_follow_the_vectors(string name)
    {
        var vector = Case("merges", name);
        var incoming = vector["incoming"]!;
        var mutation = new SyncMutation(
            Guid.NewGuid(),
            "rows",
            Guid.NewGuid(),
            incoming["fields"]?.AsObject().ToDictionary(
                field => field.Key,
                field => new SyncFieldChange(
                    JsonSerializer.SerializeToElement(field.Value!["value"]),
                    field.Value!["stamp"]!.GetValue<string>())),
            incoming["delete"]?.GetValue<string>());
        Assert.Null(SyncMerge.Validate(mutation));

        var row = InMemoryRow.From(vector["stored"]);
        if (row is null && SyncMerge.CreatesRow(mutation))
        {
            row = new InMemoryRow();
        }

        if (row is not null)
        {
            SyncMerge.Apply(row, mutation, NowOf(vector), MaxSkewOf(vector));
        }

        Assert.Equal(vector["expected"]?.ToJsonString(), row?.ToJson().ToJsonString());
    }

    private static TheoryData<string> NamesOf(string group) =>
        new(Vectors[group]!.AsArray().Select(vector => vector!["name"]!.GetValue<string>()));

    private static JsonNode Case(string group, string name) =>
        Vectors[group]!.AsArray().Single(vector => vector!["name"]!.GetValue<string>() == name)!;

    private static DateTimeOffset NowOf(JsonNode vector) => DateTimeOffset.Parse(vector["now"]!.GetValue<string>());

    private static TimeSpan MaxSkewOf(JsonNode vector) => TimeSpan.FromSeconds(vector["maxSkewSeconds"]!.GetValue<int>());

    private sealed class InMemoryRow : IMergeTarget
    {
        private readonly List<(string Field, JsonElement Value, Hlc Stamp)> _fields = [];

        public bool IsDeleted { get; private set; }

        public static InMemoryRow? From(JsonNode? stored)
        {
            if (stored is null)
            {
                return null;
            }

            var row = new InMemoryRow { IsDeleted = stored["deleted"]!.GetValue<bool>() };
            foreach (var (field, change) in stored["fields"]!.AsObject())
            {
                row._fields.Add((field, JsonSerializer.SerializeToElement(change!["value"]), Hlc.Parse(change["stamp"]!.GetValue<string>())));
            }

            return row;
        }

        public Hlc? ClockOf(string field) => _fields.Where(f => f.Field == field).Select(f => (Hlc?)f.Stamp).SingleOrDefault();

        public void Set(string field, JsonElement value, Hlc stamp)
        {
            var index = _fields.FindIndex(f => f.Field == field);
            if (index < 0)
            {
                _fields.Add((field, value, stamp));
            }
            else
            {
                _fields[index] = (field, value, stamp);
            }
        }

        public void Delete(DateTimeOffset at) => IsDeleted = true;

        public JsonNode ToJson() => new JsonObject
        {
            ["deleted"] = IsDeleted,
            ["fields"] = new JsonObject(_fields.Select(f => KeyValuePair.Create<string, JsonNode?>(
                f.Field,
                new JsonObject { ["value"] = JsonNode.Parse(f.Value.GetRawText()), ["stamp"] = f.Stamp.ToString() }))),
        };
    }
}
