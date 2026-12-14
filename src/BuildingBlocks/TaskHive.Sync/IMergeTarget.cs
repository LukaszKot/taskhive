using System.Text.Json;

using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public interface IMergeTarget
{
    bool IsDeleted { get; }

    Hlc? ClockOf(string field);

    void Set(string field, JsonElement value, Hlc stamp);

    void Delete(DateTimeOffset at);
}
