using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TaskHive.Persistence;

public sealed class Inbox<TContext>(IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<Inbox<TContext>> logger)
    : IInbox<TContext>
    where TContext : SpaceScopedDbContext
{
    public async Task HandleOnceAsync(
        string messageId,
        string handler,
        Func<IServiceProvider, CancellationToken, Task> handle,
        CancellationToken cancellationToken)
    {
        await using var strategyScope = scopes.CreateAsyncScope();
        var strategy = strategyScope.ServiceProvider.GetRequiredService<TContext>().Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(
            async token =>
            {
                await using var scope = scopes.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<TContext>();
                await using var transaction = await context.Database.BeginTransactionAsync(token);

                var inbox = context.Set<InboxMessage>();
                if (await inbox.AnyAsync(message => message.MessageId == messageId && message.Handler == handler, token))
                {
                    logger.LogInformation("Skipped message {MessageId}: {Handler} has already handled it.", messageId, handler);
                    return;
                }

                await handle(scope.ServiceProvider, token);

                inbox.Add(new InboxMessage(messageId, handler, timeProvider.GetUtcNow()));
                await context.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
            },
            cancellationToken);
    }
}
