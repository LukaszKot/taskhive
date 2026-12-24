using System.Linq.Expressions;

using TaskHive.SharedKernel.Results;
using TaskHive.SharedKernel.Sync;

namespace TaskHive.Sync;

public interface ISyncRules<TEntity>
    where TEntity : class, ISynced
{
    Expression<Func<TEntity, bool>> VisibleTo(SyncCaller caller);

    Task<Result> CanApplyAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken);

    Task AppliedAsync(SyncWrite<TEntity> write, CancellationToken cancellationToken);
}
