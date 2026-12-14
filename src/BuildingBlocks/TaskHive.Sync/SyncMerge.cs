namespace TaskHive.Sync;

public static class SyncMerge
{
    public static string? Validate(SyncMutation mutation) => throw new NotImplementedException();

    public static bool CreatesRow(SyncMutation mutation) => throw new NotImplementedException();

    public static void Apply(IMergeTarget target, SyncMutation mutation, DateTimeOffset now, TimeSpan maxSkew) =>
        throw new NotImplementedException();
}
