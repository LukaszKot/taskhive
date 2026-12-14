namespace TaskHive.Sync;

public sealed class SyncOptions
{
    public const string ProtocolHeader = "TaskHive-Sync-Protocol";

    public int PageSize { get; set; } = 500;

    public TimeSpan MaxClockSkew { get; set; } = TimeSpan.FromMinutes(5);

    public IReadOnlySet<int> ProtocolVersions { get; set; } = new HashSet<int> { 1 };
}
