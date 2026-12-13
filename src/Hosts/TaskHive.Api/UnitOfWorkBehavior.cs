using Mediator;

using Microsoft.EntityFrameworkCore;

using TaskHive.SharedKernel;

namespace TaskHive.Api;

public sealed class UnitOfWorkBehavior<TMessage, TResponse>(IEnumerable<IUnitOfWork> units)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : IBaseCommand
{
    public async ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken)
    {
        var response = await next(message, cancellationToken);

        try
        {
            await SaveAsync(cancellationToken);
        }
        catch (DbUpdateException) when (message is IIdempotentCommand)
        {
            foreach (var unit in units)
            {
                unit.DiscardChanges();
            }

            response = await next(message, cancellationToken);
            await SaveAsync(cancellationToken);
        }

        return response;
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        foreach (var unit in units)
        {
            await unit.SaveChangesAsync(cancellationToken);
        }
    }
}
