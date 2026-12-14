using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Persistence;

public sealed class FieldClocksConverter() : ValueConverter<FieldClocks, string>(
    clocks => ToJson(clocks),
    json => FromJson(json))
{
    private static string ToJson(FieldClocks clocks) => throw new NotImplementedException();

    private static FieldClocks FromJson(string json) => throw new NotImplementedException();
}
