using Mediator;

namespace TaskHive.Sync;

public sealed record PushChangesCommand(IReadOnlyList<SyncMutation> Mutations) : ICommand<PushResult>;

public sealed record PushResult(IReadOnlyList<SyncMutationResult> Results);

public sealed record SyncMutationResult(Guid MutationId, string Status, string? Reason = null)
{
    public const string Accepted = "accepted";

    public const string Rejected = "rejected";
}

public sealed class PushChangesHandler
    : ICommandHandler<PushChangesCommand, PushResult>
{
    public ValueTask<PushResult> Handle(PushChangesCommand command, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
