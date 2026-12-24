using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public static class SyncMerge
{
    public static string? Validate(SyncMutation mutation)
    {
        if (mutation.Fields is not { Count: > 0 } && mutation.Delete is null)
        {
            return "A mutation needs fields or a delete.";
        }

        if (mutation.Delete is not null && !Hlc.TryParse(mutation.Delete, out _))
        {
            return $"The delete stamp '{mutation.Delete}' is malformed.";
        }

        foreach (var (field, change) in mutation.Fields ?? new Dictionary<string, SyncFieldChange>())
        {
            if (!Hlc.TryParse(change?.Stamp, out _))
            {
                return $"The stamp of field '{field}' is malformed.";
            }
        }

        return null;
    }

    public static bool CreatesRow(SyncMutation mutation) => mutation is { Fields.Count: > 0, Delete: null };

    public static void Apply(IMergeTarget target, SyncMutation mutation, DateTimeOffset now, TimeSpan maxSkew)
    {
        if (target.IsDeleted)
        {
            return;
        }

        if (mutation.Delete is not null)
        {
            target.Delete(now);
            return;
        }

        foreach (var (field, change) in mutation.Fields!)
        {
            var stamp = Hlc.Parse(change.Stamp).Clamp(now, maxSkew);
            if (target.ClockOf(field) is { } stored && stamp <= stored)
            {
                continue;
            }

            target.Set(field, change.Value, stamp);
        }
    }
}
