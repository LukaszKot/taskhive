using System.Text.Json;

using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Persistence;

public sealed class FieldClocksConverter() : ValueConverter<FieldClocks, string>(
    clocks => ToJson(clocks),
    json => FromJson(json))
{
    private static string ToJson(FieldClocks clocks) =>
        JsonSerializer.Serialize(clocks.Fields.ToDictionary(field => field.Key, field => field.Value.ToString()));

    private static FieldClocks FromJson(string json) =>
        FieldClocks.From(JsonSerializer.Deserialize<Dictionary<string, string>>(json)!
            .Select(field => KeyValuePair.Create(field.Key, Hlc.Parse(field.Value))));
}
