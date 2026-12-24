using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public sealed class SpaceWideRules<TEntity> : ISyncRules<TEntity>
    where TEntity : class, ISynced
{
    public Expression<Func<TEntity, bool>> VisibleTo(SyncCaller caller) => _ => true;

    public Task<Result> CanApplyAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success());

    public Task AppliedAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken) => Task.CompletedTask;
}
