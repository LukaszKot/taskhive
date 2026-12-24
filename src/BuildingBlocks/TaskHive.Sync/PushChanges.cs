using Mediator;

namespace TaskHive.Sync;

public sealed record PushChangesCommand(IReadOnlyList<SyncMutation> Mutations) : ICommand<PushResult>;

public sealed record PushResult(IReadOnlyList<SyncMutationResult> Results);

public sealed record SyncMutationResult(Guid MutationId, string Status, string? Reason = null)
{
    public const string Accepted = "accepted";

    public const string Rejected = "rejected";
}

public sealed class PushChangesHandler(IEnumerable<ISyncTable> tables, TimeProvider timeProvider)
    : ICommandHandler<PushChangesCommand, PushResult>
{
    public async ValueTask<PushResult> Handle(PushChangesCommand command, CancellationToken cancellationToken)
    {
        var tablesByName = tables.ToDictionary(table => table.Name);
        var now = timeProvider.GetUtcNow();
        var results = new List<SyncMutationResult>();

        foreach (var mutation in command.Mutations)
        {
            results.Add(await ApplyAsync(tablesByName, mutation, now, cancellationToken));
        }

        return new PushResult(results);
    }

    private async Task<SyncMutationResult> ApplyAsync(
        Dictionary<string, ISyncTable> tablesByName,
        SyncMutation mutation,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!tablesByName.TryGetValue(mutation.Table ?? string.Empty, out var table))
        {
            return Rejected(mutation, $"There is no table '{mutation.Table}'.");
        }

        if (SyncMerge.Validate(mutation) is { } reason)
        {
            return Rejected(mutation, reason);
        }

        var result = await table.ApplyAsync(mutation, now, cancellationToken);

        return result.IsSuccess
            ? new SyncMutationResult(mutation.MutationId, SyncMutationResult.Accepted)
            : Rejected(mutation, result.Error!.Description);
    }

    private static SyncMutationResult Rejected(SyncMutation mutation, string reason) =>
        new(mutation.MutationId, SyncMutationResult.Rejected, reason);
}
